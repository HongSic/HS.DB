#if MSSQL_MICROSOFT
using Microsoft.Data.SqlClient;
#else
using System.Data.SqlClient;
#endif

namespace HS.Database.Result
{
    public class DBResultMSSQL : DBResultSQL
    {
        protected DBResultMSSQL() { }
        public DBResultMSSQL(SqlCommand Command) : this(Command.ExecuteReader(), Command) { }
        public DBResultMSSQL(SqlDataReader Reader) : base(Reader) { }
        public DBResultMSSQL(SqlDataReader Reader, SqlCommand Command) : base(Reader, Command) { }

        public new SqlCommand Command => (SqlCommand)base.Command;
        public new SqlDataReader Reader => (SqlDataReader)base.Reader;
    }
}
