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

        readonly DBDialectOracle dialect = new DBDialectOracle();
        public override DBDialect Dialect => dialect;
        /// <summary>표 / 열 이름에 따옴표를 붙일지 (기본 false).</summary>
        public bool EnableQuote { get { return dialect.EnableQuote; } set { dialect.EnableQuote = value; } }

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
        /// 매개변수를 이름으로 묶는다 (기본 true). false 면 드라이버 기본값인 순서대로 —
        /// 그때는 같은 이름을 SQL 에 두 번 쓸 수 없고 넣는 순서가 SQL 과 같아야 한다.
        /// </summary>
        public bool BindByName { get; set; } = true;
        /// <summary>LOB 을 처음에 함께 읽어 올 크기 (0 은 드라이버 기본값, -1 은 통째로).</summary>
        public int InitialLOBFetchSize { get; set; } = 0;

        public override DbCommand CreateCommand(string SQLQuery, params DBParam[] Params)
        {
            var cmd = (OracleCommand)base.CreateCommand(SQLQuery, Params);
            if (BindByName) cmd.BindByName = true;
            if (InitialLOBFetchSize != 0) cmd.InitialLOBFetchSize = InitialLOBFetchSize;
            return cmd;
        }

        /// <summary>INSERT ... RETURNING 열 INTO 로 새 값을 읽는다 (수로 된 열).</summary>
        public override object ExecuteInsertKey(string SQLQuery, string KeyColumn, params DBParam[] param)
        {
            if (string.IsNullOrEmpty(KeyColumn)) throw new System.ArgumentNullException(nameof(KeyColumn));
            using (var cmd = (OracleCommand)CreateCommand(BuildInsertKeySQL(SQLQuery, KeyColumn), param))
            {
                cmd.BindByName = true;
                var key = new OracleParameter(":hs_new_key", OracleDbType.Decimal) { Direction = System.Data.ParameterDirection.Output };
                cmd.Parameters.Add(key);
                cmd.ExecuteNonQuery();
                object value = key.Value;
                if (value == null || value is System.DBNull) return null;
                if (value is Oracle.ManagedDataAccess.Types.OracleDecimal)
                {
                    var number = (Oracle.ManagedDataAccess.Types.OracleDecimal)value;
                    return number.IsNull ? null : (object)number.Value;
                }
                return value;
            }
        }
        internal string BuildInsertKeySQL(string SQLQuery, string KeyColumn) => SQLQuery.TrimEnd().TrimEnd(';') + " RETURNING " + GetQuote(KeyColumn) + " INTO :hs_new_key";

        /// <summary>트랜잭션 없이 명령만 만든다 (옛 API — 새 코드는 CreateCommand).</summary>
        public static OracleCommand CommandBuilder(OracleConnection Connect, string SQLQuery, params DBParam[] Params)
        {
            var cmd = new OracleCommand(SQLQuery, Connect);
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
    }
}
