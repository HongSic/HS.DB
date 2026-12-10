using HS.Database.Manager;
using Oracle.ManagedDataAccess.Client;
using System;

namespace HS.Database.Command
{
    public class DBCommandOracle : DBCommandSQL
    {
        public DBManagerOracle Manager { get; private set; }
        public OracleCommand Command => (OracleCommand)DbCommand;

        public DBCommandOracle(DBManagerOracle Manager, string SQLQuery) : base(Manager, SQLQuery) { this.Manager = Manager; }

        public DBCommand Add(string Key, object Value, OracleDbType Type)
        {
            Command.Parameters.Add(Key, Type).Value = Value ?? DBNull.Value;
            return this;
        }
    }
}
