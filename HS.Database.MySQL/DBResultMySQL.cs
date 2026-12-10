#if MYSQL_CONNECTOR
using MySqlConnector;
#else
using MySql.Data.MySqlClient;
#endif

namespace HS.Database.Result
{
    public class DBResultMySQL : DBResultSQL
    {
        protected DBResultMySQL() { }
        public DBResultMySQL(MySqlCommand Command) : this(Command.ExecuteReader(), Command) { }
        public DBResultMySQL(MySqlDataReader Reader) : base(Reader) { }
        public DBResultMySQL(MySqlDataReader Reader, MySqlCommand Command) : base(Reader, Command) { }

        public new MySqlCommand Command => (MySqlCommand)base.Command;
        public new MySqlDataReader Reader => (MySqlDataReader)base.Reader;
    }
}
