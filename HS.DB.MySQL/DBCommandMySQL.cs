using HS.DB.Manager;
using MySql.Data.MySqlClient;
using System;

namespace HS.DB.Command
{
    public class DBCommandMySQL : DBCommandSQL
    {
        public DBManagerMySQL Manager { get; private set; }
        public MySqlCommand Command => (MySqlCommand)DbCommand;

        public DBCommandMySQL(DBManagerMySQL Manager, string SQLQuery) : base(Manager, SQLQuery) { this.Manager = Manager; }

        public DBCommand Add(string Key, object Value, MySqlDbType Type)
        {
            Command.Parameters.Add(Key, Type).Value = Value ?? DBNull.Value;
            return this;
        }
    }
}
