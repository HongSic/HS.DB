#if MSSQL_MICROSOFT
using Microsoft.Data.SqlClient;
#else
using System.Data.SqlClient;
#endif
using HS.DB.Command;
using HS.DB.Connection;
using HS.DB.Result;
using System.Data.Common;
#if !NET20
using System.Threading.Tasks;
#endif

namespace HS.DB.Manager
{
    public class DBManagerMSSQL : DBManagerSQL
    {
        private DBConnectionMSSQL conn;

        public override string GetQuote(string Keyword) => $"[{Keyword}]";
        /// <summary>
        /// MSSQL(2012~). ORDER BY 가 있는 질의여야 한다.
        /// </summary>
        /// <param name="SQLQuery"></param>
        /// <param name="Offset"></param>
        /// <param name="Count"></param>
        /// <returns></returns>
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} OFFSET {Offset} ROWS FETCH NEXT {Count} ROWS ONLY" : SQLQuery;

        internal DBManagerMSSQL(DBConnectionMSSQL Connector) : base(Connector)
        {
            conn = Connector;
        }

        public override DBCommand Prepare(string SQLQuery) { return new DBCommandMSSQL(this, SQLQuery); }
        public override DBResult CreateResult(DbCommand Command, DbDataReader Reader) => new DBResultMSSQL((SqlDataReader)Reader, (SqlCommand)Command);

        #region ExcuteRaw
        /// <summary>읽개를 그대로 (닫는 것은 받은 쪽).</summary>
        public SqlDataReader ExcuteRaw(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return (SqlDataReader)cmd.ExecuteReader(); }
#if !NET20
        public async Task<SqlDataReader> ExcuteRawAsync(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return (SqlDataReader)await cmd.ExecuteReaderAsync().ConfigureAwait(false); }
#endif
        public int ExcuteRawNonQuery(string SQLQuery, params DBParam[] param) => ExcuteNonQuery(SQLQuery, param);
#if !NET20
        public Task<int> ExcuteRawNonQueryAsync(string SQLQuery, params DBParam[] param) => ExcuteNonQueryAsync(SQLQuery, param);
#endif
        #endregion

        public override string GetLastInsert(string Table) => "select @@identity";

        /// <summary>트랜잭션 없이 명령만 만든다 (옛 API — 새 코드는 CreateCommand).</summary>
        public static SqlCommand CommandBuilder(SqlConnection Connect, string SQLQuery, params DBParam[] Params)
        {
            var cmd = new SqlCommand(SQLQuery, Connect);
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
    }
}
