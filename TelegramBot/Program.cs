using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Telegram.Bot;
using Telegram.Bot.Exceptions;
using Telegram.Bot.Extensions.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

namespace SWTelegramAPI
{
    /// <summary>
    /// Database-driven Telegram bot.
    ///
    /// Bot commands, responses and menu structures are stored in SQL Server tables
    /// (SysBotComandos, SysBotComandos_VND, SysBotComandos_CF) rather than in code.
    /// This means non-technical users can update bot flows through the admin panel
    /// without redeploying the bot.
    ///
    /// Architecture:
    ///   - Each user message is matched to a SysBotComandos row by TAG.
    ///   - If the row has child commands (TAGPAI match), a menu is rendered.
    ///   - If the row has a COMANDO (SQL), it is executed and the result sent back.
    ///   - If the row has a DESCRICAOSQL, it populates {PLACEHOLDERS} in DESCRICAO/TEXTO.
    ///
    /// User type routing (SYSBOTUSUARIOS.TIPO):
    ///   Default  → SysBotComandos     (regular users)
    ///   TIPO = 5 → SysBotComandos_VND (salesperson view)
    ///   TIPO = 10 → SysBotComandos_CF  (end-customer view)
    ///
    /// Required environment variables:
    ///   TELEGRAM_BOT_TOKEN — Bot API token from @BotFather
    ///   SQL_PASSWORD       — SQL Server sa password (used in connection strings)
    /// </summary>
    class Program
    {
        /// <summary>
        /// Telegram bot API token. Read from environment variable to avoid committing secrets.
        /// Set via: set TELEGRAM_BOT_TOKEN=123456789:ABCDEF...
        /// </summary>
        public static string token_telegram =
            Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN")
            ?? throw new InvalidOperationException(
                "TELEGRAM_BOT_TOKEN environment variable is not set. " +
                "Get a token from @BotFather and set the variable before running.");

        /// <summary>
        /// Builds an Entity Framework connection string for a client (end-customer) database.
        /// The SQL Server password is read from the SQL_PASSWORD environment variable.
        /// </summary>
        /// <param name="bd">Database (catalog) name.</param>
        /// <param name="ip">SQL Server IP address or hostname.</param>
        public static string ConectaBancoClienteFinalporConnectionString(string bd, string ip)
        {
            string sqlPassword = Environment.GetEnvironmentVariable("SQL_PASSWORD")
                ?? throw new InvalidOperationException("SQL_PASSWORD environment variable is not set.");

            return $@"metadata=res://*/dbClienteFinal.csdl|res://*/dbClienteFinal.ssdl|res://*/dbClienteFinal.msl;" +
                   $@"provider=System.Data.SqlClient;" +
                   $@"provider connection string='data source={ip};initial catalog={bd};" +
                   $@"user id=sa;password={sqlPassword};MultipleActiveResultSets=True;App=EntityFramework';";
        }

        /// <summary>
        /// Builds an Entity Framework connection string for the integrator (hub) database.
        /// </summary>
        /// <param name="bd">Database (catalog) name.</param>
        /// <param name="ip">SQL Server IP address or hostname.</param>
        public static string ConectaBancoIntegrador(string bd, string ip)
        {
            string sqlPassword = Environment.GetEnvironmentVariable("SQL_PASSWORD")
                ?? throw new InvalidOperationException("SQL_PASSWORD environment variable is not set.");

            return $@"metadata=res://*/dbIntegrador.csdl|res://*/dbIntegrador.ssdl|res://*/dbIntegrador.msl;" +
                   $@"provider=System.Data.SqlClient;" +
                   $@"provider connection string='data source={ip};initial catalog={bd};" +
                   $@"integrated security=false;User Id=sa;Password={sqlPassword};" +
                   $@"MultipleActiveResultSets=True;App=EntityFramework';";
        }

        /// <summary>
        /// Appends an entry to the TELEGRAM_LOG table in the integrator database.
        /// Used to keep a full audit trail of all bot interactions per user.
        /// </summary>
        public static void SalvaLog_INTEGRADORES(
            string codusu, string idchat, string conexao_integrador,
            string conexaocliente, string msg)
        {
            try
            {
                INTEGRADORESEntities integradores = new INTEGRADORESEntities();

                if (integradores.Database.Connection.State == ConnectionState.Closed)
                    integradores.Database.Connection.Open();

                var comando = integradores.Database.Connection.CreateCommand();

                try
                {
                    comando.CommandText =
                        $"INSERT INTO TELEGRAM_LOG (INTEGRADOR, CLIENTE, IDCHAT, CODUSU, MSG) " +
                        $"VALUES ('{conexao_integrador}', '{conexaocliente}', '{idchat}', {codusu}, " +
                        $"'{msg.Replace("'", "\"")}')";

                    comando.ExecuteReader();
                }
                catch (Exception ex)
                {
                    SalvaLog("Erro ao gravar log", "Erro: " + ex.Message + " | SQL: " + comando.CommandText);
                }
            }
            catch { }
        }

        /// <summary>
        /// Replaces template placeholders in a SQL command or message text.
        ///
        /// Supported placeholders:
        ///   {username}      → User's display name
        ///   :codcligrupo    → Client group code
        ///   :codbotusuario  → Bot user ID (primary key in SYSBOTUSUARIOS)
        ///   bdcliente       → Client database name
        ///   bdintegrador    → Integrator database name
        ///   :codigovnd      → Salesperson code
        /// </summary>
        public static string TrocaString(
            string comando, int codcligru = 0, int codusu = 0, string usuario = "",
            string bancocliente = "", string bancointegrador = "", int codvnd = 0, int codbotusuario = 0)
        {
            if (comando == null) return comando;

            comando = Regex.Replace(comando, "{username}", usuario, RegexOptions.IgnoreCase);
            comando = Regex.Replace(comando, ":codcligrupo", codcligru.ToString(), RegexOptions.IgnoreCase);
            comando = Regex.Replace(comando, ":codbotusuario", codbotusuario.ToString(), RegexOptions.IgnoreCase);
            comando = Regex.Replace(comando, "bdcliente", bancocliente, RegexOptions.IgnoreCase);
            comando = Regex.Replace(comando, "bdintegrador", bancointegrador, RegexOptions.IgnoreCase);
            comando = Regex.Replace(comando, ":codigovnd", codvnd.ToString(), RegexOptions.IgnoreCase);

            return comando;
        }

        /// <summary>
        /// Sends a text message to one or more Telegram chat IDs.
        ///
        /// Accepts a comma-separated list of recipients in the id parameter.
        /// Normalizes common HTML tags (case-insensitive) so the bot can send
        /// Telegram HTML-formatted messages regardless of the case used in the database.
        /// </summary>
        static async Task enviarmsg(string id, string msg, ITelegramBotClient botClient)
        {
            // Support comma-separated recipient list
            List<string> lista_dest = id.Contains(",")
                ? id.Split(',').ToList()
                : new List<string> { id };

            // Decode HTML entities and normalize tag casing for Telegram's HTML parser
            msg = msg.Replace("&lt;", "<").Replace("&gt;", ">");
            msg = msg.Replace("<BR>", Environment.NewLine).Replace("<br>", Environment.NewLine);
            msg = Regex.Replace(msg, "</?B>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</?STRONG>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</?I>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</?EM>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</?S>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</?STRIKE>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</?DEL>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</?INS>", m => m.Value.ToLower(), RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "</A>", "</a>", RegexOptions.IgnoreCase);
            msg = Regex.Replace(msg, "<A ", "<a ", RegexOptions.IgnoreCase);

            foreach (string destinatario in lista_dest)
            {
                await botClient.SendTextMessageAsync(
                    chatId: destinatario.Trim(),
                    text: msg,
                    parseMode: ParseMode.Html);
            }
        }

        /// <summary>
        /// Core message renderer. Executes the bot command associated with <paramref name="sysBot"/>
        /// and sends the resulting text or menu to the user.
        ///
        /// Execution flow:
        ///   1. Check whether sysBot has child commands (menu node) or is a leaf node.
        ///   2. For leaf nodes: optionally execute DESCRICAOSQL (populates {PLACEHOLDERS} in TEXTO),
        ///      then execute COMANDO (main query), then send the resulting TEXTO/TEXTO2/TEXTO3.
        ///   3. For menu nodes: render children as numbered/lettered options and send the menu.
        ///   4. If TAGSEGUINTE1/2/3 is set, chain into the next command automatically.
        ///   5. If TAGFUNC is set, treat it as a sub-routine and save the return tag.
        ///
        /// Parameter substitution in SQL strings uses :PAR_<name> tokens, resolved from SysBotPar.
        /// </summary>
        public static async Task envia_msg_final_bot(
            DataTable dt_pai, string TAG, string idchat,
            dbClienteFinalEntities contextcliente, SysBotComandos sysBot,
            ClientesGrupos clientesGrupos, TELEGRAM_USUARIOS usuario,
            SYSBOTUSUARIOS sysbotusuario, int codvnd,
            string conexaocliente, string conexaointegrador,
            ITelegramBotClient botClient, string parametro_entrada = "")
        {
            DateTime hora_inicio = DateTime.Now;
            string parametro_campo = "";
            string parametro_valor = "";
            string comando = "";
            List<SysBotComandos> sysBot_filhos = null;

            // --- Load child commands based on the current user type ---
            // User type routes to different command tables so the same bot
            // can serve different audiences with distinct menu trees.
            if (!string.IsNullOrEmpty(sysBot.TAG))
            {
                string queryFilhos = BuildQueryFilhos("SysBotComandos", sysBot.TAG);

                if (sysbotusuario.TIPO == 5)
                    queryFilhos = BuildQueryFilhos("SysBotComandos_VND", sysBot.TAG);
                else if (sysbotusuario.TIPO == 10)
                    queryFilhos = BuildQueryFilhos("SysBotComandos_CF", sysBot.TAG);

                sysBot_filhos = contextcliente.Database
                    .SqlQuery<SysBotComandos>(queryFilhos).ToList();
            }

            DataTable dt_comando = new DataTable();
            string tags = "";

            if (sysBot_filhos == null || sysBot_filhos.Count == 0)
            {
                // Leaf node — execute the command and produce a single response
                string resultado = "";

                if (sysBot.TIPO >= 10 && string.IsNullOrEmpty(parametro_entrada))
                {
                    resultado = TrocaString(sysBot.DESCRICAO,
                        clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                        sysbotusuario.NOME, conexaocliente, conexaointegrador,
                        Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                    if (!string.IsNullOrEmpty(sysBot.DESCRICAOSQL))
                    {
                        // DESCRICAOSQL fills {PLACEHOLDERS} in DESCRICAO before the main COMANDO runs
                        comando = TrocaString(sysBot.DESCRICAOSQL,
                            clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                            sysbotusuario.NOME, conexaocliente, conexaointegrador,
                            Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                        comando = ResolveSysBotPar(comando, contextcliente, sysbotusuario, conexaointegrador, conexaocliente);

                        try
                        {
                            if (contextcliente.Database.Connection.State == ConnectionState.Closed)
                                contextcliente.Database.Connection.Open();

                            var cmdchave = contextcliente.Database.Connection.CreateCommand();
                            cmdchave.CommandText = comando;
                            DataTable dt = new DataTable();
                            dt.Load(cmdchave.ExecuteReader());

                            // Save any PAR_ columns returned by DESCRICAOSQL for later use
                            SaveParColumns(dt, sysBot, contextcliente, sysbotusuario,
                                out parametro_campo, out parametro_valor);

                            if (!string.IsNullOrEmpty(sysBot.DESCRICAO))
                            {
                                resultado = TrocaString(sysBot.DESCRICAO,
                                    clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                                    sysbotusuario.NOME, conexaocliente, conexaointegrador,
                                    Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                                if (dt.Rows.Count > 0)
                                    foreach (DataColumn col in dt.Columns)
                                        resultado = Regex.Replace(resultado,
                                            $"{{{col.ColumnName.ToUpper()}}}", dt.Rows[0][col.ColumnName].ToString(),
                                            RegexOptions.IgnoreCase);
                            }
                            else if (dt.Rows.Count > 0)
                                resultado = dt.Rows[0][0].ToString();
                        }
                        catch (Exception ex)
                        {
                            SalvaLog("", $"Erro DESCRICAOSQL TAG:{sysBot.TAG}: {ex.Message}",
                                sysbotusuario.CODBOTUSUARIO.ToString(), sysbotusuario.IDCHAT.ToString(),
                                conexaointegrador, conexaocliente);
                        }
                    }
                }
                else if (string.IsNullOrEmpty(sysBot.COMANDO))
                {
                    // Static text node — TEXTO is returned as-is (no SQL execution)
                    if (!string.IsNullOrEmpty(sysBot.TEXTO))
                    {
                        resultado = TrocaString(sysBot.TEXTO,
                            clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                            sysbotusuario.NOME, conexaocliente, conexaointegrador,
                            Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));
                    }

                    if (!string.IsNullOrEmpty(sysBot.TAGSEGUINTE1))
                        tags = sysBot.TAGSEGUINTE1;
                }
                else
                {
                    // Dynamic command node — COMANDO is a SQL query whose results populate TEXTO
                    comando = TrocaString(sysBot.COMANDO,
                        clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                        sysbotusuario.NOME, conexaocliente, conexaointegrador,
                        Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));
                    comando = Regex.Replace(comando, ":param1", parametro_entrada, RegexOptions.IgnoreCase);
                    comando = ResolveSysBotPar(comando, contextcliente, sysbotusuario, conexaointegrador, conexaocliente);

                    try
                    {
                        if (contextcliente.Database.Connection.State == ConnectionState.Closed)
                            contextcliente.Database.Connection.Open();

                        var cmdchave = contextcliente.Database.Connection.CreateCommand();
                        cmdchave.CommandText = comando;
                        dt_comando = new DataTable();
                        dt_comando.Load(cmdchave.ExecuteReader());
                    }
                    catch (Exception ex)
                    {
                        SalvaLog("", $"Erro COMANDO TAG:{sysBot.TAG}: {ex.Message}",
                            sysbotusuario.CODBOTUSUARIO.ToString(), sysbotusuario.IDCHAT.ToString(),
                            conexaointegrador, conexaocliente);
                    }

                    SaveParColumns(dt_comando, sysBot, contextcliente, sysbotusuario,
                        out parametro_campo, out parametro_valor);

                    // Determine which text field to use based on the TEXTO column in the result
                    int tipo_texto = dt_comando.Columns.IndexOf("TEXTO") >= 0 && dt_comando.Rows.Count > 0
                        ? Convert.ToInt32(dt_comando.Rows[0]["TEXTO"].ToString())
                        : 1;

                    // Routing to next TAG — support TAGFUNC (sub-routine) over TAGSEGUINTE
                    if (!string.IsNullOrEmpty(sysBot.TAGFUNC))
                    {
                        Salva_SysBotPar(sysBot, contextcliente, sysbotusuario,
                            "par_" + sysBot.TAGFUNC + "TagSeg", sysBot.TAGSEGUINTE1);
                        tags = sysBot.TAGFUNC;
                    }
                    else
                    {
                        tags = sysBot.TAGSEGUINTE1 ?? "";
                        if (dt_comando.Columns.IndexOf("TAGSEGUINTE") >= 0 && dt_comando.Rows.Count > 0)
                        {
                            string tagSeg = dt_comando.Rows[0]["TAGSEGUINTE"].ToString();
                            tags = tagSeg == "1" ? sysBot.TAGSEGUINTE1
                                 : tagSeg == "2" ? sysBot.TAGSEGUINTE2
                                 : tagSeg == "3" ? sysBot.TAGSEGUINTE3
                                 : tagSeg;
                        }
                    }

                    // Build the response text — pick from TEXTO/TEXTO2/TEXTO3 based on tipo_texto
                    string textoBase = tipo_texto == 3 ? sysBot.TEXTO3
                                     : tipo_texto == 2 ? sysBot.TEXTO2
                                     : sysBot.TEXTO;

                    if (!string.IsNullOrEmpty(textoBase))
                    {
                        resultado = TrocaString(textoBase,
                            clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                            sysbotusuario.NOME, conexaocliente, conexaointegrador,
                            Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                        if (dt_comando.Rows.Count > 0)
                            foreach (DataColumn col in dt_comando.Columns)
                                resultado = Regex.Replace(resultado,
                                    $"{{{col.ColumnName.ToUpper()}}}", dt_comando.Rows[0][col.ColumnName].ToString(),
                                    RegexOptions.IgnoreCase);
                    }
                    else if (dt_comando.Rows.Count > 0
                             && !comando.ToUpper().Contains("TAGSEGUINTE")
                             && string.IsNullOrEmpty(sysBot.TAGSEGUINTE1))
                    {
                        resultado = dt_comando.Rows[0][0].ToString();
                    }
                }

                resultado = resultado?.Replace(Environment.NewLine, "\n") ?? "";

                // Send the result back to Telegram
                if (!string.IsNullOrEmpty(resultado))
                {
                    try
                    {
                        Salva_log_envio(sysBot, contextcliente, sysbotusuario,
                            resultado, parametro_campo, parametro_valor);

                        bool pedirContinuar = dt_comando.Columns.IndexOf("PC") >= 0
                            && dt_comando.Rows.Count > 0
                            && dt_comando.Rows[0]["PC"].ToString() == "1";

                        if (pedirContinuar)
                        {
                            var rkm = new ReplyKeyboardMarkup(
                                new[] { new[] { new KeyboardButton("Continuar") } })
                            {
                                OneTimeKeyboard = true,
                                ResizeKeyboard = true
                            };

                            await botClient.SendTextMessageAsync(
                                chatId: idchat, text: resultado,
                                parseMode: ParseMode.Html, replyMarkup: rkm);
                        }
                        else
                        {
                            await botClient.SendTextMessageAsync(
                                chatId: idchat, text: resultado,
                                parseMode: ParseMode.Html,
                                replyMarkup: new ReplyKeyboardRemove());
                        }
                    }
                    catch (Exception ex)
                    {
                        SalvaLog_INTEGRADORES(sysbotusuario.CODBOTUSUARIO.ToString(),
                            sysbotusuario.CELULAR.ToString(), conexaointegrador, conexaocliente,
                            "Erro ao enviar mensagem: " + ex.Message);

                        await botClient.SendTextMessageAsync(
                            chatId: idchat,
                            text: "A opção selecionada não existe. Por favor, digite 'menu' para ver o menu principal.",
                            replyMarkup: new ReplyKeyboardRemove());
                    }
                }

                // Chain to the next tag automatically (TAGSEGUINTE)
                if (!string.IsNullOrEmpty(tags))
                {
                    foreach (string tagSeguinte in tags.Split(';'))
                    {
                        if (string.IsNullOrWhiteSpace(tagSeguinte)) continue;

                        string _tagSeguinte = tagSeguinte.Trim();
                        sysBot = LoadSysBotByTag(contextcliente, _tagSeguinte, sysbotusuario.TIPO);

                        if (sysBot != null)
                        {
                            bool hasPc = dt_comando.Columns.IndexOf("PC") >= 0
                                && dt_comando.Rows.Count > 0
                                && dt_comando.Rows[0]["PC"].ToString() != "0";

                            if (hasPc)
                            {
                                // Store the pending tag — the next user message will continue from here
                                if (contextcliente.Database.Connection.State == ConnectionState.Closed)
                                    contextcliente.Database.Connection.Open();

                                var cmd = contextcliente.Database.Connection.CreateCommand();
                                cmd.CommandText =
                                    $"DELETE FROM SYSBOTUSUARIOS_TAGSEGUINTE WHERE CODBOTUSUARIO = {sysbotusuario.CODBOTUSUARIO}; " +
                                    $"INSERT INTO SYSBOTUSUARIOS_TAGSEGUINTE (tag, codbotusuario) VALUES ('{_tagSeguinte}', {sysbotusuario.CODBOTUSUARIO})";
                                cmd.ExecuteReader();
                            }
                            else
                            {
                                envia_msg_final_bot(dt_comando, _tagSeguinte, idchat, contextcliente,
                                    sysBot, clientesGrupos, usuario, sysbotusuario,
                                    codvnd, conexaocliente, conexaointegrador, botClient);
                            }
                        }
                    }
                }
            }
            else
            {
                // Menu node — build a list message from all child commands
                string descricao_menu = TrocaString(sysBot.DESCRICAO,
                    clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                    sysbotusuario.NOME, conexaocliente, conexaointegrador,
                    Convert.ToInt32(sysbotusuario.CODVND));

                // Run DESCRICAOSQL on the menu header to allow dynamic menu titles
                if (!string.IsNullOrEmpty(sysBot.DESCRICAOSQL))
                {
                    comando = TrocaString(sysBot.DESCRICAOSQL,
                        clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                        sysbotusuario.NOME, conexaocliente, conexaointegrador,
                        Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                    comando = ResolveSysBotPar(comando, contextcliente, sysbotusuario, conexaointegrador, conexaocliente);

                    try
                    {
                        if (contextcliente.Database.Connection.State == ConnectionState.Closed)
                            contextcliente.Database.Connection.Open();

                        var cmdchave = contextcliente.Database.Connection.CreateCommand();
                        cmdchave.CommandText = comando;
                        DataTable dt = new DataTable();
                        dt.Load(cmdchave.ExecuteReader());

                        if (!string.IsNullOrEmpty(sysBot.DESCRICAO))
                        {
                            descricao_menu = TrocaString(sysBot.DESCRICAO,
                                clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                                sysbotusuario.NOME, conexaocliente, conexaointegrador,
                                Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                            if (dt.Rows.Count > 0)
                                foreach (DataColumn col in dt.Columns)
                                    descricao_menu = Regex.Replace(descricao_menu,
                                        $"{{{col.ColumnName.ToUpper()}}}", dt.Rows[0][col.ColumnName].ToString(),
                                        RegexOptions.IgnoreCase);
                        }
                        else if (dt.Rows.Count > 0)
                            descricao_menu = dt.Rows[0][0].ToString();
                    }
                    catch (Exception ex)
                    {
                        SalvaLog("", $"Erro DESCRICAOSQL menu TAG:{sysBot.TAG}: {ex.Message}",
                            sysbotusuario.CODBOTUSUARIO.ToString(), sysbotusuario.IDCHAT.ToString(),
                            conexaointegrador, conexaocliente);
                    }
                }

                // Assemble the menu message line by line
                string msg_final = descricao_menu + "\n";

                foreach (SysBotComandos filho in sysBot_filhos)
                {
                    bool permite_executar = true;

                    // COMANDODECIDE: optional SQL that gates whether this menu item is shown.
                    // If it returns rows → show; if empty → hide.
                    if (!string.IsNullOrEmpty(filho.COMANDODECIDE))
                    {
                        try
                        {
                            comando = TrocaString(filho.COMANDODECIDE,
                                clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                                sysbotusuario.NOME, conexaocliente, conexaointegrador,
                                Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                            if (contextcliente.Database.Connection.State == ConnectionState.Closed)
                                contextcliente.Database.Connection.Open();

                            var cmdchave = contextcliente.Database.Connection.CreateCommand();
                            cmdchave.CommandText = comando;
                            DataTable dt = new DataTable();
                            dt.Load(cmdchave.ExecuteReader());
                            permite_executar = dt.Rows.Count > 0;
                        }
                        catch { }
                    }

                    if (!permite_executar) continue;

                    string desc_filho = TrocaString(filho.DESCRICAO,
                        clientesGrupos.codcligru, Convert.ToInt32(sysbotusuario.CODUSUARIO),
                        sysbotusuario.NOME, conexaocliente, conexaointegrador,
                        Convert.ToInt32(sysbotusuario.CODVND), Convert.ToInt32(sysbotusuario.CODBOTUSUARIO));

                    msg_final += "\n" + filho.RESP
                        + (!string.IsNullOrEmpty(filho.RESP) ? " - " : "")
                        + desc_filho;
                }

                try
                {
                    if (!string.IsNullOrEmpty(msg_final))
                    {
                        Salva_log_envio(sysBot, contextcliente, sysbotusuario,
                            msg_final, parametro_campo, parametro_valor);

                        await botClient.SendTextMessageAsync(
                            chatId: idchat, text: msg_final,
                            parseMode: ParseMode.Html,
                            replyMarkup: new ReplyKeyboardRemove());
                    }
                }
                catch (Exception ex)
                {
                    SalvaLog_INTEGRADORES(sysbotusuario.CODBOTUSUARIO.ToString(),
                        sysbotusuario.CELULAR.ToString(), conexaointegrador, conexaocliente,
                        "Erro ao enviar menu: " + ex.Message);

                    await botClient.SendTextMessageAsync(
                        chatId: idchat,
                        text: $"Desculpe, ocorreu um erro ao processar sua mensagem: {ex.Message}",
                        replyMarkup: new ReplyKeyboardRemove());
                }
            }
        }

        // ─── Helper: builds the SQL UNION query to load child commands ───────────────

        /// <summary>
        /// Builds the UNION query that loads child commands from both the client's
        /// local table and the system (_sys) table, with client-local records taking
        /// precedence (overridable by matching TAG+TAGPAI).
        /// </summary>
        private static string BuildQueryFilhos(string tabela, string tagPai)
        {
            return $@"
                SELECT * FROM {tabela}
                WHERE upper(replace(TAGPAI, '/', '')) = '{tagPai}'
                UNION ALL
                SELECT * FROM _sys..{tabela} ss
                WHERE NOT EXISTS (
                    SELECT * FROM {tabela} s
                    WHERE s.TAG = ss.TAG AND ss.tagpai = s.tagpai
                )
                AND upper(replace(TAGPAI, '/', '')) = '{tagPai}'
                ORDER BY resp, ordem";
        }

        /// <summary>
        /// Loads a SysBotComandos row by TAG, routing to the correct table
        /// based on the user type.
        /// </summary>
        private static SysBotComandos LoadSysBotByTag(
            dbClienteFinalEntities ctx, string tag, int? tipo)
        {
            string tabela = tipo == 5 ? "SysBotComandos_VND"
                          : tipo == 10 ? "SysBotComandos_CF"
                          : "SysBotComandos";

            string sql = $@"
                SELECT * FROM {tabela}
                WHERE upper(replace(TAG, '/', '')) = '{tag}'
                UNION ALL
                SELECT * FROM _sys..{tabela} ss
                WHERE NOT EXISTS (SELECT * FROM {tabela} s WHERE s.TAG = ss.TAG)
                AND upper(replace(TAG, '/', '')) = '{tag}'";

            return ctx.Database.SqlQuery<SysBotComandos>(sql).FirstOrDefault();
        }

        /// <summary>
        /// Resolves :PAR_ tokens in a SQL string by looking up their values in SysBotPar.
        /// Loops until all :PAR_ tokens are replaced or the safety limit (100) is reached.
        /// </summary>
        private static string ResolveSysBotPar(
            string comando, dbClienteFinalEntities ctx,
            SYSBOTUSUARIOS sysbotusuario,
            string conexaoIntegrador, string conexaoCliente)
        {
            if (!comando.ToUpper().Contains(":PAR_"))
                return comando;

            int count = 0;
            while (comando.ToUpper().Contains(":PAR_"))
            {
                string par = comando.Substring(comando.ToUpper().IndexOf(":PAR_"));
                par = par.Split(new[] { Environment.NewLine }, StringSplitOptions.None).First();
                if (par.IndexOf(" ") > 0) par = par.Substring(0, par.IndexOf(" "));
                if (par.IndexOf(",") > 0) par = par.Substring(0, par.IndexOf(","));
                if (par.IndexOf("'") > 0) par = par.Substring(0, par.IndexOf("'"));
                par = par.Replace(":", "").Replace("'", "").Replace(Environment.NewLine, "").Replace(",", "").Trim();

                SysBotPar found = ctx.Database
                    .SqlQuery<SysBotPar>(
                        $"SELECT * FROM SysBotPar WHERE upper(PARAMETRO_CAMPO) = '{par.ToUpper()}' " +
                        $"AND CODBOTUSUARIO = {sysbotusuario.CODBOTUSUARIO} ORDER BY data DESC")
                    .FirstOrDefault();

                if (found?.PARAMETRO_CAMPO != null)
                    comando = Regex.Replace(comando, ":" + found.PARAMETRO_CAMPO, found.PARAMETRO_VALOR, RegexOptions.IgnoreCase);
                else
                    comando = comando.Replace(":" + par, "null");

                if (++count >= 100)
                {
                    SalvaLog_INTEGRADORES(sysbotusuario.CODBOTUSUARIO.ToString(),
                        sysbotusuario.CELULAR.ToString(), conexaoIntegrador, conexaoCliente,
                        $"Loop de substituição de parâmetro atingiu o limite: {par}");
                    break;
                }
            }

            return comando;
        }

        /// <summary>
        /// Saves columns prefixed with PAR_ from a DataTable result back to SysBotPar.
        /// Used to persist intermediate parameter values between sequential bot commands.
        /// </summary>
        private static void SaveParColumns(
            DataTable dt, SysBotComandos sysBot,
            dbClienteFinalEntities ctx, SYSBOTUSUARIOS sysbotusuario,
            out string parametro_campo, out string parametro_valor)
        {
            parametro_campo = "";
            parametro_valor = "";

            if (dt.Rows.Count == 0) return;

            foreach (DataColumn col in dt.Columns)
            {
                if (col.ColumnName.ToUpper().StartsWith("PAR_"))
                {
                    parametro_campo = col.ColumnName.ToUpper();
                    parametro_valor = dt.Rows[0][col.ColumnName].ToString();
                    Salva_SysBotPar(sysBot, ctx, sysbotusuario, parametro_campo, parametro_valor);
                }
            }
        }

        // Placeholder stubs — implemented in other source files of the project
        static void SalvaLog(string tipo, string msg, string codbotusuario = "",
            string idchat = "", string conexaoIntegrador = "", string conexaoCliente = "") { }
        static void Salva_log_envio(SysBotComandos sysBot, dbClienteFinalEntities ctx,
            SYSBOTUSUARIOS sysbotusuario, string resultado,
            string campo, string valor) { }
        static void Salva_SysBotPar(SysBotComandos sysBot, dbClienteFinalEntities ctx,
            SYSBOTUSUARIOS sysbotusuario, string campo, string valor) { }
    }
}
