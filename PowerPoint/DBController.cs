using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.Common;
using System.Dynamic;

namespace PainelCliente.Controllers
{
    public class DBController
    {
        /// <summary>
        /// Converts a DbDataReader into a list of dictionaries, one per row.
        /// Each dictionary maps column name → value, allowing dynamic access
        /// without needing a strongly-typed model for every result set.
        /// </summary>
        public static List<Dictionary<string, object>> Read(DbDataReader reader)
        {
            var expandolist = new List<Dictionary<string, object>>();

            foreach (var item in reader)
            {
                IDictionary<string, object> expando = new ExpandoObject();
                foreach (PropertyDescriptor pd in TypeDescriptor.GetProperties(item))
                {
                    expando.Add(pd.Name, pd.GetValue(item));
                }
                expandolist.Add(new Dictionary<string, object>(expando));
            }

            return expandolist;
        }

        /// <summary>
        /// Builds an Entity Framework connection string for a client database.
        ///
        /// Credentials are read from environment variables — never hardcoded:
        ///   SQL_SERVER    — IP address or hostname of the SQL Server
        ///   SQL_PASSWORD  — SQL Server sa password
        /// </summary>
        /// <param name="bd">Database (catalog) name.</param>
        public static string ConectaBancoClienteFinalporConnectionString(string bd)
        {
            string sqlServer = Environment.GetEnvironmentVariable("SQL_SERVER")
                ?? throw new InvalidOperationException(
                    "SQL_SERVER environment variable is not set.");

            string sqlPassword = Environment.GetEnvironmentVariable("SQL_PASSWORD")
                ?? throw new InvalidOperationException(
                    "SQL_PASSWORD environment variable is not set.");

            return $@"metadata=res://*/dbClienteFinal.csdl|res://*/dbClienteFinal.ssdl|res://*/dbClienteFinal.msl;" +
                   $@"provider=System.Data.SqlClient;" +
                   $@"provider connection string='data source={sqlServer};initial catalog={bd};" +
                   $@"persist security info=True;user id=sa;password={sqlPassword};" +
                   $@"MultipleActiveResultSets=True;App=EntityFramework';";
        }
    }
}
