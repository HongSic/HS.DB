#if MSSQL_MICROSOFT
using Microsoft.Data.SqlClient;
#else
using System.Data.SqlClient;
#endif
using HS.Database.Command;
using HS.Database.Connection;
using HS.Database.Result;
using System.Data.Common;
#if !NET20
using System.Threading.Tasks;
#endif

namespace HS.Database.Manager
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

        #region ExecuteRaw
        /// <summary>읽개를 그대로 (닫는 것은 받은 쪽).</summary>
        public SqlDataReader ExecuteRaw(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return (SqlDataReader)cmd.ExecuteReader(); }
#if !NET20
        public async Task<SqlDataReader> ExecuteRawAsync(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return (SqlDataReader)await cmd.ExecuteReaderAsync().ConfigureAwait(false); }
#endif
        public int ExecuteRawNonQuery(string SQLQuery, params DBParam[] param) => ExecuteNonQuery(SQLQuery, param);
#if !NET20
        public Task<int> ExecuteRawNonQueryAsync(string SQLQuery, params DBParam[] param) => ExecuteNonQueryAsync(SQLQuery, param);
#endif
        #endregion

        /// <summary>따로 실행하는 질의라서 @@identity (트리거가 넣은 행의 값이 올 수 있다 — 될 수 있으면 ExecuteInsert).</summary>
        public override string GetLastInsert(string Table) => "select @@identity";
        public override string LastInsertSQL => "SELECT SCOPE_IDENTITY()";

        /// <summary>트랜잭션 없이 명령만 만든다 (옛 API — 새 코드는 CreateCommand).</summary>
        public static SqlCommand CommandBuilder(SqlConnection Connect, string SQLQuery, params DBParam[] Params)
        {
            var cmd = new SqlCommand(SQLQuery, Connect);
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
    }
}
