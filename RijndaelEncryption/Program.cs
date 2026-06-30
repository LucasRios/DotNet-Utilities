using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace SWCriadorToken
{
    /// <summary>
    /// Token generator using Rijndael-256 (AES-256) symmetric encryption.
    ///
    /// The encryption key and IV must match on both ends (encryptor and decryptor).
    /// The default values here are the same used by the SQL Server CLR extension
    /// in the GestaoMax platform, so tokens generated here can be decrypted inside
    /// SQL Server stored procedures and vice-versa.
    ///
    /// To override the key or IV, set the environment variables:
    ///   RIJNDAEL_CRYPTO_KEY  — 32-byte value encoded as Base64 (256 bits)
    ///   RIJNDAEL_IV          — 16 comma-separated hex byte values (128-bit IV)
    /// </summary>
    class Program
    {
        // 128-bit Initialization Vector (16 bytes).
        // Each entry is a hex byte value; the pattern must be identical across all
        // systems that exchange encrypted tokens.
        // Override via RIJNDAEL_IV env var (comma-separated hex bytes, e.g. "0x50,0x08,...")
        private static byte[] bIV = LoadIV();

        // 256-bit encryption key encoded as Base64.
        // The decoded bytes must be exactly 32 bytes long.
        // Override via RIJNDAEL_CRYPTO_KEY env var.
        private static readonly string cryptoKey = LoadCryptoKey();

        /// <summary>
        /// Loads the AES IV from environment variable or uses the built-in default.
        /// </summary>
        private static byte[] LoadIV()
        {
            string envIV = Environment.GetEnvironmentVariable("RIJNDAEL_IV");
            if (!string.IsNullOrEmpty(envIV))
            {
                // Expect comma-separated hex values: "0x50,0x08,0xF1,..."
                string[] parts = envIV.Split(',');
                byte[] iv = new byte[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                    iv[i] = Convert.ToByte(parts[i].Trim(), 16);
                return iv;
            }

            // Default IV — matches the SQL CLR extension implementation.
            // Replace with your own 16-byte IV in production.
            return new byte[] {
                0x50, 0x08, 0xF1, 0xDD, 0xDE, 0x3C, 0xF2, 0x18,
                0x44, 0x74, 0x19, 0x2C, 0x53, 0x49, 0xAB, 0xBC
            };
        }

        /// <summary>
        /// Loads the AES-256 key from environment variable or uses the built-in default.
        /// </summary>
        private static string LoadCryptoKey()
        {
            string envKey = Environment.GetEnvironmentVariable("RIJNDAEL_CRYPTO_KEY");
            if (!string.IsNullOrEmpty(envKey))
                return envKey;

            // Default key (Base64 of "Criptografias com Rijndael / AES").
            // Replace with your own 32-byte key in production.
            return "Q3JpcHRvZ3JhZmlhcyBjb20gUmluamRhZWwgLyBBRVM=";
        }

        /// <summary>
        /// Encrypts a plain-text string using Rijndael-256 (AES-256) and returns
        /// the result as a Base64 string.
        ///
        /// The output is compatible with the SQL Server CLR function that uses
        /// the same key and IV.
        /// </summary>
        /// <param name="texto">Plain text to encrypt.</param>
        /// <returns>Base64-encoded cipher text, or "-1" on error.</returns>
        static string Criptografar(string texto)
        {
            try
            {
                // Decode the Base64 key and convert the plain text to UTF-8 bytes
                byte[] bKey = Convert.FromBase64String(cryptoKey);
                byte[] bText = new UTF8Encoding().GetBytes(texto);

                // Instantiate Rijndael (AES) with 256-bit key size
                Rijndael rijndael = new RijndaelManaged();
                rijndael.KeySize = 256;

                // Write the encrypted bytes into a MemoryStream
                MemoryStream mStream = new MemoryStream();
                CryptoStream encryptor = new CryptoStream(
                    mStream,
                    rijndael.CreateEncryptor(bKey, bIV),
                    CryptoStreamMode.Write);

                encryptor.Write(bText, 0, bText.Length);
                encryptor.FlushFinalBlock();

                // Return the cipher text as a Base64 string for safe transport/storage
                return Convert.ToBase64String(mStream.ToArray());
            }
            catch (Exception ex)
            {
                Console.WriteLine("Erro ao criptografar: " + ex.Message);
                return "-1";
            }
        }

        /// <summary>
        /// Decrypts a Base64-encoded cipher text that was previously encrypted
        /// with <see cref="Criptografar"/> (or the equivalent SQL CLR function).
        /// </summary>
        /// <param name="text">Base64-encoded cipher text.</param>
        /// <returns>Decrypted plain text string, or null if input is empty.</returns>
        public static string Descriptografar(string text)
        {
            try
            {
                if (string.IsNullOrEmpty(text))
                    return null;

                // Decode both the key and the cipher text from Base64
                byte[] bKey = Convert.FromBase64String(cryptoKey);
                byte[] bText = Convert.FromBase64String(text);

                Rijndael rijndael = new RijndaelManaged();
                rijndael.KeySize = 256;

                MemoryStream mStream = new MemoryStream();
                CryptoStream decryptor = new CryptoStream(
                    mStream,
                    rijndael.CreateDecryptor(bKey, bIV),
                    CryptoStreamMode.Write);

                decryptor.Write(bText, 0, bText.Length);
                decryptor.FlushFinalBlock();

                return new UTF8Encoding().GetString(mStream.ToArray());
            }
            catch (Exception ex)
            {
                throw new ApplicationException("Erro ao descriptografar", ex);
            }
        }

        /// <summary>
        /// Builds an Entity Framework connection string for the client database.
        /// The SQL Server password is read from the SQL_PASSWORD environment variable.
        /// </summary>
        /// <param name="bd">Database (catalog) name.</param>
        /// <param name="ip">SQL Server IP address or hostname.</param>
        public static string ConectaBancoClienteFinalporConnectionString(string bd, string ip)
        {
            // Read the SQL Server password from an environment variable — never hardcode it.
            string sqlPassword = Environment.GetEnvironmentVariable("SQL_PASSWORD")
                ?? throw new InvalidOperationException("SQL_PASSWORD environment variable is not set.");

            return $@"metadata=res://*/dbClienteFinal.csdl|res://*/dbClienteFinal.ssdl|res://*/dbClienteFinal.msl;" +
                   $@"provider=System.Data.SqlClient;" +
                   $@"provider connection string='data source={ip};initial catalog={bd};" +
                   $@"persist security info=True;user id=sa;password={sqlPassword};" +
                   $@"MultipleActiveResultSets=True;App=EntityFramework';";
        }

        /// <summary>
        /// Builds an Entity Framework connection string for the integrator (hub) database.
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

        static void Main(string[] args)
        {
            // --- Quick smoke test ---
            // Encrypt a sample token string and immediately decrypt it to verify round-trip.
            // Replace the values below with any plain text you want to test.
            string samplePlainText = "your-database;192.168.1.100;2024-01-01 08:00:00;USER_TOKEN_ID";
            string encrypted = Criptografar(samplePlainText);
            string decrypted = Descriptografar(encrypted);

            Console.WriteLine("Original : " + samplePlainText);
            Console.WriteLine("Encrypted: " + encrypted);
            Console.WriteLine("Decrypted: " + decrypted);
            Console.WriteLine("Match    : " + (samplePlainText == decrypted));

            // --- Batch token generation ---
            // Reads all active connections from the INTEGRADORES hub database and
            // generates/updates a 'tokenexterno' field for each active user in each
            // client database. The token format is:
            //   "<db_name>;<ip>;<timestamp>;<user_id>"
            // This token is later used to authenticate deep-link access without a login prompt.
            try
            {
                dbIntegradoresEntities contextintegradores = new dbIntegradoresEntities();

                foreach (CONEXOES conexao in contextintegradores.CONEXOES.Where(x => x.isbloqueado != 1).ToList())
                {
                    try
                    {
                        // Open a separate connection to each client's database
                        dbIntegradorEntities contextintegrador =
                            new dbIntegradorEntities(ConectaBancoIntegrador(conexao.connectionstring, conexao.ip));

                        Console.WriteLine("Processing: " + conexao.connectionstring);

                        foreach (AspNetUsers usuario in contextintegrador.AspNetUsers.Where(x => x.isativo == 1).ToList())
                        {
                            // Token payload: db;ip;timestamp;userId
                            DateTime data = DateTime.Now;
                            string texto = $"{conexao.connectionstring};{conexao.ip};{data:yyyy-MM-dd HH:mm:ss};{usuario.Id}";

                            string criptografado = Criptografar(texto);
                            if (criptografado != "-1")
                            {
                                try
                                {
                                    // Persist the new token back to the user record
                                    usuario.tokenexterno = criptografado;
                                    contextintegrador.Entry(usuario).State = System.Data.Entity.EntityState.Modified;
                                }
                                catch (Exception e)
                                {
                                    Console.WriteLine("Erro ao salvar token: " + texto + " - " + e.Message);
                                }
                            }
                        }

                        contextintegrador.SaveChanges();
                    }
                    catch (Exception e)
                    {
                        Console.WriteLine("Erro ao processar conexão: " + e.Message);
                    }
                }
            }
            catch (Exception e)
            {
                Console.Write("Erro geral: " + e.Message);
            }

            Console.Write("Concluído.");
        }
    }
}
