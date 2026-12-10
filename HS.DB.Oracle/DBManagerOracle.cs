using HS.DB.Command;
using HS.DB.Connection;
using HS.DB.Result;
using Oracle.ManagedDataAccess.Client;
using System.Data.Common;
using System.Threading.Tasks;

namespace HS.DB.Manager
{
    public class DBManagerOracle : DBManagerSQL
    {
        private DBConnectionOracle conn;

        public override char StatementPrefix => ':';
        public override string GetQuote(string Keyword) => EnableQuote ? $"\"{Keyword}\"" : Keyword;
        /// <summary>
        /// ROWNUM 방식 (모든 판). Offset 은 0 부터 (다른 DBMS 와 같게).
        /// </summary>
        /// <param name="SQLQuery"></param>
        /// <param name="Offset"></param>
        /// <param name="Count"></param>
        /// <returns></returns>
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count)
        {
            return Count > 0 ? $"SELECT * FROM (SELECT a.*, ROWNUM rnum FROM ({SQLQuery}) a WHERE ROWNUM <= {Count + Offset}) WHERE rnum > {Offset}" : SQLQuery;
        }

        /// <summary>
        /// Turn off Quote when Oracle build SQL query
        /// </summary>
        public bool EnableQuote { get; set; } = false;

        internal DBManagerOracle(DBConnectionOracle Connector) : base(Connector)
        {
            conn = Connector;
        }

        public override DBCommand Prepare(string SQLQuery) { return new DBCommandOracle(this, SQLQuery); }
        public override DBResult CreateResult(DbCommand Command, DbDataReader Reader) => new DBResultOracle((OracleDataReader)Reader, (OracleCommand)Command);

        #region ExcuteRaw
        /// <summary>명령만 만든다 (트랜잭션 중이면 그 트랜잭션으로).</summary>
        public OracleCommand Build(string SQLQuery, params DBParam[] param) { return (OracleCommand)CreateCommand(SQLQuery, param); }
        public int ExcuteRawNonQuery(string SQLQuery, params DBParam[] param) => ExcuteNonQuery(SQLQuery, param);
        public Task<int> ExcuteRawNonQueryAsync(string SQLQuery, params DBParam[] param) => ExcuteNonQueryAsync(SQLQuery, param);
        #endregion

        public override string GetLastInsert(string Table) => "select nextval() from " + Table;

        /// <summary>트랜잭션 없이 명령만 만든다 (옛 API — 새 코드는 CreateCommand).</summary>
        public static OracleCommand CommandBuilder(OracleConnection Connect, string SQLQuery, params DBParam[] Params)
        {
            var cmd = new OracleCommand(SQLQuery, Connect);
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
    }
}
