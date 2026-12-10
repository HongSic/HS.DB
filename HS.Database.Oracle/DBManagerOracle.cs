using HS.Database.Command;
using HS.Database.Connection;
using HS.Database.Result;
using Oracle.ManagedDataAccess.Client;
using System.Data.Common;
using System.Threading.Tasks;

namespace HS.Database.Manager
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

        #region ExecuteRaw
        /// <summary>명령만 만든다 (트랜잭션 중이면 그 트랜잭션으로).</summary>
        public OracleCommand Build(string SQLQuery, params DBParam[] param) { return (OracleCommand)CreateCommand(SQLQuery, param); }
        public int ExecuteRawNonQuery(string SQLQuery, params DBParam[] param) => ExecuteNonQuery(SQLQuery, param);
        public Task<int> ExecuteRawNonQueryAsync(string SQLQuery, params DBParam[] param) => ExecuteNonQueryAsync(SQLQuery, param);
        #endregion

        /// <summary>
        /// Oracle 에는 "마지막으로 넣은 값" 을 읽는 공통 질의가 없다 (예전의 select nextval() 은 틀린 SQL 이었다).
        /// INSERT ... RETURNING 열 INTO :값 과 출력 매개변수 (DBParamSQL.Direction) 를 쓰거나, 시퀀스이름.CURRVAL 을 직접 읽는다.
        /// </summary>
        public override string GetLastInsert(string Table) { throw new System.NotSupportedException("Oracle: INSERT ... RETURNING 열 INTO :값 (출력 매개변수) 또는 시퀀스.CURRVAL 을 쓰세요"); }

        /// <summary>
        /// 매개변수를 이름으로 묶는다 (기본은 드라이버 기본값인 순서대로 — 예전 동작).
        /// 같은 이름을 SQL 에 두 번 쓰거나 넣는 순서가 SQL 과 다르면 켜야 한다.
        /// </summary>
        public bool BindByName { get; set; } = false;
        /// <summary>LOB 을 처음에 함께 읽어 올 크기 (0 은 드라이버 기본값, -1 은 통째로).</summary>
        public int InitialLOBFetchSize { get; set; } = 0;

        public override DbCommand CreateCommand(string SQLQuery, params DBParam[] Params)
        {
            var cmd = (OracleCommand)base.CreateCommand(SQLQuery, Params);
            if (BindByName) cmd.BindByName = true;
            if (InitialLOBFetchSize != 0) cmd.InitialLOBFetchSize = InitialLOBFetchSize;
            return cmd;
        }

        public override string GetDBValue(object Value)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            // 글자 → 날짜 바꾸기는 세션 설정 (NLS) 을 타므로 리터럴로 쓴다
            if (Value is System.DateTime) return "TIMESTAMP '" + ((System.DateTime)Value).ToString("yyyy-MM-dd HH:mm:ss.fff", inv) + "'";
            if (Value is System.DateTimeOffset) return "TIMESTAMP '" + ((System.DateTimeOffset)Value).ToString("yyyy-MM-dd HH:mm:ss.fff zzz", inv) + "'";
            if (Value is byte[] || Value is System.Collections.Generic.List<byte>) return "HEXTORAW('" + HS.Utils.DBUtils.ToHex((System.Collections.Generic.IEnumerable<byte>)Value) + "')";
            return base.GetDBValue(Value);
        }

        /// <summary>트랜잭션 없이 명령만 만든다 (옛 API — 새 코드는 CreateCommand).</summary>
        public static OracleCommand CommandBuilder(OracleConnection Connect, string SQLQuery, params DBParam[] Params)
        {
            var cmd = new OracleCommand(SQLQuery, Connect);
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
    }
}
