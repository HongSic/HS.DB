#if MSSQL_MICROSOFT
using Microsoft.Data.SqlClient;
#else
using System.Data.SqlClient;
#endif
using HS.DB.Manager;
using System;
using System.Data;

namespace HS.DB.Command
{
    public class DBCommandMSSQL : DBCommandSQL
    {
        public DBManagerMSSQL Manager { get; private set; }
        public SqlCommand Command => (SqlCommand)DbCommand;

        public DBCommandMSSQL(DBManagerMSSQL Manager, string SQLQuery) : base(Manager, SQLQuery) { this.Manager = Manager; }

        public DBCommand Add(string Key, object Value, SqlDbType Type)
        {
            Command.Parameters.Add(Key, Type).Value = Value ?? DBNull.Value;
            return this;
        }
    }
}
