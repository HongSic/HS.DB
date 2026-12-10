using HS.Database.Manager;
#if MYSQL_CONNECTOR
using MySqlConnector;
#else
using MySql.Data.MySqlClient;
#endif
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database.Connection
{
    public class DBConnectionMySQL : DBConnectionSQL
    {
        public const int PORT = 3306;
        public const string KIND = "MySQL";

        DBManagerMySQL manager;
        private DBConnectionMySQL(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param) : base(Server, ID, PW, DB, Timeout, Param)
        {
            this.Param = Param;
            manager = new DBManagerMySQL(this);
            Connector = new MySqlConnection(ConnectionString);
            Attach(Connector, manager);
        }

        public override string ConnectionString
        {
            get 
            {
                var sqlBuilder = new MySqlConnectionStringBuilder
                {
                    Server = Server,

                    UserID = ID,
                    Password = PW,
                    Database = DB,
                    ConnectionTimeout = (uint)Timeout,
                };
                if (Param != null) foreach (var pair in Param)
                {
                    if (string.Equals(pair.Key, "Port", StringComparison.InvariantCultureIgnoreCase))
                    {
                        uint port;
                        uint.TryParse(pair.Value, out port);
                        sqlBuilder.Port = port < 1 ? PORT : port;
                    }
                    else sqlBuilder.Add(pair.Key, pair.Value);
                }
                return sqlBuilder.ToString();
            }
        }
        public MySqlConnection Connector { get; private set; }

        public override string Kind { get { return KIND; } }

        public static implicit operator MySqlConnection(DBConnectionMySQL connection) { return connection.Connector; }
        public static implicit operator DBConnectionMySQL(MySqlConnection connector) { return FromConnector(connector); }

        public static DBConnectionMySQL FromConnector(MySqlConnection connector)
        {
            if (connector == null) return null;

            var builder = new MySqlConnectionStringBuilder(connector.ConnectionString);
            var param = DBConnectionUtils.CreateParamDictionary();
            DBConnectionUtils.AddParam(param, "Port", builder.Port);

            foreach (var key in builder.Keys)
            {
                var name = key == null ? null : key.ToString();
                if (name == null || name.Trim().Length == 0) continue;
                if (DBConnectionUtils.IsKey(name, "Server", "Host", "Port", "User ID", "UserID", "Password", "Database", "Connection Timeout")) continue;
                DBConnectionUtils.AddParam(param, name, builder[name]?.ToString());
            }

            return new DBConnectionMySQL(builder.Server, builder.UserID, builder.Password, builder.Database, (int)builder.ConnectionTimeout, param);
        }


        #region Connect
        public static DBManagerMySQL Connect(string Server, string ID, string PW, string DB, int Timeout) { return Connect(Server, PORT, ID, PW, DB, Timeout); }
        public static DBManagerMySQL Connect(string Server, int Port, string ID, string PW, string DB, int Timeout)
        {
            return Connect(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
            });
        }
        /// <summary>연결을 만들기만 한다 (열지 않음).</summary>
        public static DBConnectionMySQL Create(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) => new DBConnectionMySQL(Server, ID, PW, DB, Timeout, Param);
        public static DBManagerMySQL Connect(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param)
        {
            DBConnectionMySQL conn = new DBConnectionMySQL(Server, ID, PW, DB, Timeout, Param);
            return (DBManagerMySQL)conn.Open();
        }

        public static async Task<DBManagerMySQL> ConnectAsync(string Server, string ID, string PW, string DB, int Timeout) { return await ConnectAsync(Server, PORT, ID, PW, DB, Timeout); }
        public static async Task<DBManagerMySQL> ConnectAsync(string Server, int Port, string ID, string PW, string DB, int Timeout)
        {
            return await ConnectAsync(Server, ID, PW, DB, Timeout, new Dictionary<string, string>()
            {
                { "Port", Port.ToString() },
            });
        }
        public static async Task<DBManagerMySQL> ConnectAsync(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param)
        {
            DBConnectionMySQL conn = new DBConnectionMySQL(Server, ID, PW, DB, Timeout, Param);
            return (DBManagerMySQL)await conn.OpenAsync();
        }
        #endregion
    }
}
