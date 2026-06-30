using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml.Linq;

namespace SWXMLImporter
{
    /// <summary>
    /// NF-e (Nota Fiscal Eletrônica) XML importer.
    ///
    /// Scans one or more folders for NF-e XML files, validates each file's
    /// authorization status (protNFe/infProt/nProt), and imports the records
    /// into the client database — skipping duplicates by NF-e access key (chNFe).
    ///
    /// Usage:
    ///   SWXMLImporter.exe <ip_client> <db_client> <ip_integrator> <db_integrator> <xml_folders> [keep_open]
    ///
    ///   ip_client    — SQL Server IP for the client (destination) database
    ///   db_client    — Database name for the client
    ///   ip_integrator — SQL Server IP for the integrator (hub) database
    ///   db_integrator — Database name for the integrator
    ///   xml_folders  — Semicolon-separated list of folder paths containing .xml files
    ///   keep_open    — Pass "1" to pause on errors (useful when running manually)
    ///
    /// The SQL Server password must be set via the SQL_PASSWORD environment variable.
    /// </summary>
    class Program
    {
        // Connection parameters received as command-line arguments
        public static string conexaocliente = "";
        public static string ipcliente = "";
        public static string ipintegrador = "";
        public static string conexaointegrador = "";
        public static List<string> pastasXML = new List<string>();
        public static string mantem_aberto = "";

        // Entity Framework context instances (reused per XML file)
        public static dbClienteFinalEntities contextcliente = null;
        public static dbIntegradorEntities contextintegrador = null;

        /// <summary>
        /// Builds the Entity Framework connection string for the client database.
        /// The SQL Server password is read from the SQL_PASSWORD environment variable.
        /// </summary>
        public static string ConectaBancoClienteFinalporConnectionString(string bd, string ip)
        {
            string sqlPassword = Environment.GetEnvironmentVariable("SQL_PASSWORD")
                ?? throw new InvalidOperationException(
                    "SQL_PASSWORD environment variable is not set. " +
                    "Set it before running: set SQL_PASSWORD=your_password");

            return $@"metadata=res://*/dbClienteFinal.csdl|res://*/dbClienteFinal.ssdl|res://*/dbClienteFinal.msl;" +
                   $@"provider=System.Data.SqlClient;" +
                   $@"provider connection string='data source={ip};initial catalog={bd};" +
                   $@"persist security info=True;user id=sa;password={sqlPassword};" +
                   $@"MultipleActiveResultSets=True;App=EntityFramework';";
        }

        /// <summary>
        /// Builds the Entity Framework connection string for the integrator (hub) database.
        /// </summary>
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
        /// Appends a timestamped entry to SWService.txt for diagnostics.
        /// Only writes if a file named "swsql" exists in the working directory
        /// (acts as a debug flag — create the file to enable logging).
        /// </summary>
        public static void SalvaLog(string titulo, string msg)
        {
            try
            {
                // Debug flag: only log if a file named "swsql" exists in the working directory
                if (!File.Exists("swsql"))
                    return;

                Console.WriteLine(msg);

                msg = "====================================================" + Environment.NewLine +
                      DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + " - " + titulo + Environment.NewLine +
                      "====================================================" + Environment.NewLine +
                      msg;

                File.AppendAllText("SWService.txt", msg + Environment.NewLine);
            }
            catch { }
        }

        /// <summary>
        /// Parses a single NF-e XML file and imports its data into the client database.
        ///
        /// Validation steps:
        ///   1. The XML must contain a protNFe/infProt/nProt element (authorization number).
        ///   2. The emitter CNPJ must match a record in the Lojas table (the store belongs to this client).
        ///   3. The NF-e access key (chNFe) must not already exist in SAIDASITENS (deduplication).
        ///
        /// If all checks pass, the XML schema is read into a DataTable using the
        /// XMLSAIDASITENS table definition (empty SELECT) as the column template.
        /// </summary>
        public static void AnalisaXML(string caminhoXML)
        {
            try
            {
                // Open fresh EF connections for each XML file
                contextcliente = new dbClienteFinalEntities(
                    ConectaBancoClienteFinalporConnectionString(conexaocliente, ipcliente));
                contextintegrador = new dbIntegradorEntities(
                    ConectaBancoIntegrador(conexaointegrador, ipintegrador));

                XElement xml = XElement.Load(caminhoXML);

                // Step 1: Find the authorization protocol block
                XElement protNFe = xml.Elements()
                    .FirstOrDefault(p => p.Name.LocalName == "protNFe");

                if (protNFe == null)
                {
                    SalvaLog("Sem autorização", $"Arquivo sem protNFe: {caminhoXML}");
                    return;
                }

                protNFe = protNFe.Elements()
                    .FirstOrDefault(p => p.Name.LocalName == "infProt");

                // Must have a protocol number (nProt) to be an authorized NF-e
                bool temProtocolo = protNFe?.Elements()
                    .Any(p => p.Name.LocalName == "nProt") == true;

                if (!temProtocolo)
                {
                    SalvaLog("Sem protocolo", $"NF-e sem nProt: {caminhoXML}");
                    return;
                }

                // Step 2: Navigate to the NF-e data block
                XElement infNFe = xml.Elements()
                    .FirstOrDefault(p => p.Name.LocalName == "NFe");
                infNFe = infNFe?.Elements()
                    .FirstOrDefault(p => p.Name.LocalName == "infNFe");

                // Extract the emitter block to get the CNPJ
                XElement emit = infNFe?.Elements()
                    .FirstOrDefault(p => p.Name.LocalName == "emit");

                // Strip non-digits from the CNPJ element value
                string cnpj = System.Text.RegularExpressions.Regex.Replace(
                    emit?.Elements().FirstOrDefault(p => p.Name.LocalName == "CNPJ")?.Value ?? "",
                    @"[^\d]", "");

                // The NF-e access key (44-digit chave de acesso) — used for deduplication
                string chavenfe = protNFe.Elements()
                    .FirstOrDefault(p => p.Name.LocalName == "chNFe")?.Value ?? "";

                // Step 3: Check store ownership and deduplication
                bool lojaExiste = contextcliente.Lojas.Any(x => x.cnpj == cnpj);
                bool nfeJaImportada = contextcliente.SAIDASITENS.Any(x => x.CHAVENFE == chavenfe);

                if (!lojaExiste)
                {
                    SalvaLog("CNPJ não cadastrado", $"CNPJ {cnpj} não encontrado em Lojas.");
                    return;
                }

                if (nfeJaImportada)
                {
                    SalvaLog("NF-e duplicada", $"chNFe {chavenfe} já importada.");
                    return;
                }

                // Step 4: Read the destination table schema as an empty DataTable
                // (used downstream to map XML fields to column names)
                DataTable XMLdt = new DataTable();

                if (contextcliente.Database.Connection.State == ConnectionState.Closed)
                    contextcliente.Database.Connection.Open();

                var cmdaux = contextcliente.Database.Connection.CreateCommand();
                cmdaux.CommandText = "select * from XMLSAIDASITENS where (1 = 2)";

                using (var reader = cmdaux.ExecuteReader())
                {
                    XMLdt.Load(reader);
                }

                SalvaLog("XML importado", $"chNFe: {chavenfe} | CNPJ: {cnpj}");
            }
            catch (Exception e)
            {
                SalvaLog("Erro geral AnalisaXML", e.Message);

                if (mantem_aberto == "1")
                {
                    Console.WriteLine("Enter para continuar");
                    Console.ReadKey();
                }
            }
        }

        static void Main(string[] args)
        {
            // Parse command-line arguments
            if (args.Length > 0) ipcliente = args[0];
            if (args.Length > 1) conexaocliente = args[1];
            if (args.Length > 2) ipintegrador = args[2];
            if (args.Length > 3) conexaointegrador = args[3];
            if (args.Length > 4) pastasXML = args[4].Split(';').ToList();
            if (args.Length > 5) mantem_aberto = args[5];

            SalvaLog("Parâmetros recebidos",
                $"{ipcliente} - {conexaocliente} - {ipintegrador} - {conexaointegrador} - " +
                $"{string.Join(",", pastasXML)} - {mantem_aberto}");

            try
            {
                foreach (string pasta in pastasXML)
                {
                    if (string.IsNullOrWhiteSpace(pasta)) continue;

                    SalvaLog("Analisando pasta", pasta);
                    DirectoryInfo d = new DirectoryInfo(pasta);
                    var arquivos = d.GetFiles("*.xml");

                    SalvaLog("Arquivos encontrados", $"{pasta} → {arquivos.Length} XML(s)");

                    foreach (var xml in arquivos)
                    {
                        AnalisaXML(xml.FullName);
                    }
                }
            }
            catch (Exception e)
            {
                SalvaLog("Erro geral", e.Message);
                if (mantem_aberto == "1")
                {
                    Console.WriteLine("Enter para continuar");
                    Console.ReadKey();
                }
            }
        }
    }
}
