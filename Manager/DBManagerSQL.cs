using HS.Database.Command;
using HS.Database.Connection;
using HS.Database.Result;
using HS.Utils;
using System.Data;
using System.Data.Common;
#if !NET20
using System.Threading;
using System.Threading.Tasks;
#endif

namespace HS.Database.Manager
{
    /// <summary>
    /// ADO.NET (<see cref="DbConnection"/>) 드라이버를 쓰는 관리자의 공통 부분: 명령 만들기 / 실행 / 트랜잭션.
    /// DB 종류별 클래스는 SQL 방언 (따옴표, LIMIT, 마지막 INSERT 값 ...) 만 정한다.
    /// 트랜잭션 중이면 여기서 만드는 모든 명령이 그 트랜잭션에 들어간다.
    /// </summary>
    public abstract class DBManagerSQL : DBManager
    {
        readonly DBConnectionSQL conn;
        protected DBManagerSQL(DBConnectionSQL Connector) { conn = Connector; }

        public override DBConnection Connector { get { return conn; } }
        /// <summary>드라이버 연결 (형식을 가리지 않고).</summary>
        public DbConnection DbConnector => conn.DbConnector;

        #region Transaction
        private DBTransaction _Transaction;
        public override DBTransaction BeginTransaction() { return Begin(DbConnector.BeginTransaction()); }
        public override DBTransaction BeginTransaction(IsolationLevel isolation) { return Begin(DbConnector.BeginTransaction(isolation)); }
        DBTransaction Begin(DbTransaction Transaction)
        {
            // 드라이버가 겹친 트랜잭션을 이미 막지만, 막지 않는 드라이버도 같은 동작이 되게
            if (_Transaction != null) { Transaction.Dispose(); throw new System.InvalidOperationException("이미 열린 트랜잭션이 있습니다"); }
            return _Transaction = new DBTransaction(Transaction, t => { if (_Transaction == t) _Transaction = null; });
        }
        public override DbTransaction Transaction => _Transaction == null ? null : _Transaction.DbTransaction;
        #endregion

        /// <summary>드라이버 명령을 만든다 (트랜잭션 중이면 그 트랜잭션으로, 매개변수 포함). 닫는 것은 받은 쪽.</summary>
        public virtual DbCommand CreateCommand(string SQLQuery, params DBParam[] Params)
        {
            var cmd = DbConnector.CreateCommand();
            cmd.CommandText = SQLQuery;
            if (_Transaction != null) cmd.Transaction = _Transaction.DbTransaction;
            if (CommandTimeout >= 0) cmd.CommandTimeout = CommandTimeout;
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
        /// <summary>읽개를 결과로 감싼다 (결과를 닫으면 명령도 닫힘). DB 종류별 결과 형식을 주려면 재정의.</summary>
        public virtual DBResult CreateResult(DbCommand Command, DbDataReader Reader) => new DBResultSQL(Reader, Command);

        public override DBCommand Prepare(string SQLQuery) { return new DBCommandSQL(this, SQLQuery); }

        #region ExecuteArea
        public override DBResult Execute(string SQLQuery, params DBParam[] param)
        {
            var cmd = CreateCommand(SQLQuery, param);
            try { return CreateResult(cmd, cmd.ExecuteReader()); }
            catch { cmd.Dispose(); throw; }
        }
#if !NET20
        public override async Task<DBResult> ExecuteAsync(string SQLQuery, params DBParam[] param)
        {
            var cmd = CreateCommand(SQLQuery, param);
            try { return CreateResult(cmd, await cmd.ExecuteReaderAsync().ConfigureAwait(false)); }
            catch { cmd.Dispose(); throw; }
        }
#endif
        public override int ExecuteNonQuery(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return cmd.ExecuteNonQuery(); }
#if !NET20
        public override async Task<int> ExecuteNonQueryAsync(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return await cmd.ExecuteNonQueryAsync().ConfigureAwait(false); }
#endif
        public override object ExecuteOnce(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return cmd.ExecuteScalar(); }
#if !NET20
        public override async Task<object> ExecuteOnceAsync(string SQLQuery, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return await cmd.ExecuteScalarAsync().ConfigureAwait(false); }
#endif

#if !NET20
        // 취소: 드라이버에 그대로 넘긴다 (실행 중인 명령도 끊는다)
        public override async Task<DBResult> ExecuteAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param)
        {
            var cmd = CreateCommand(SQLQuery, param);
            try { return CreateResult(cmd, await cmd.ExecuteReaderAsync(Cancel).ConfigureAwait(false)); }
            catch { cmd.Dispose(); throw; }
        }
        public override async Task<int> ExecuteNonQueryAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return await cmd.ExecuteNonQueryAsync(Cancel).ConfigureAwait(false); }
        public override async Task<object> ExecuteOnceAsync(string SQLQuery, CancellationToken Cancel, params DBParam[] param) { using (var cmd = CreateCommand(SQLQuery, param)) return await cmd.ExecuteScalarAsync(Cancel).ConfigureAwait(false); }
#endif
        #endregion

        public override string GetJSON(string SQLQuery, bool Bracket = true, params DBParam[] param)
        {
            using (var cmd = CreateCommand(SQLQuery, param))
            using (var reader = cmd.ExecuteReader()) return DBUtils.ToJSON(reader, Bracket);
        }

        public override void Dispose()
        {
            var t = _Transaction;
            if (t != null) t.Dispose();   // 확정하지 않은 것은 되돌린다
            conn.Close();
        }
    }
}
