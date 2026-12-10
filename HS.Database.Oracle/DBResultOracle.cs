using Oracle.ManagedDataAccess.Client;

namespace HS.Database.Result
{
    public class DBResultOracle : DBResultSQL
    {
        protected DBResultOracle() { }
        public DBResultOracle(OracleCommand Command) : this(Command.ExecuteReader(), Command) { }
        public DBResultOracle(OracleDataReader Reader) : base(Reader) { }
        public DBResultOracle(OracleDataReader Reader, OracleCommand Command) : base(Reader, Command) { }

        public new OracleCommand Command => (OracleCommand)base.Command;
        public new OracleDataReader Reader => (OracleDataReader)base.Reader;
    }
}
