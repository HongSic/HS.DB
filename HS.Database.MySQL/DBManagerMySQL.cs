using HS.Database.Command;
using HS.Database.Connection;
using HS.Database.Result;
#if MYSQL_CONNECTOR
using MySqlConnector;
#else
using MySql.Data.MySqlClient;
#endif
using System.Data.Common;
using System.Threading.Tasks;

namespace HS.Database.Manager
{
    public class DBManagerMySQL : DBManagerSQL
    {
        private DBConnectionMySQL conn;

        public override string GetQuote(string Keyword) => $"`{Keyword}`";
        public override string ApplyLimitBuild(string SQLQuery, int Offset, int Count) => Count > 0 ? $"{SQLQuery} LIMIT {Offset}, {Count}" : SQLQuery;

        internal DBManagerMySQL(DBConnectionMySQL Connector) : base(Connector)
        {
            conn = Connector;
        }

        public override DBCommand Prepare(string SQLQuery) { return new DBCommandMySQL(this, SQLQuery); }
        public override DBResult CreateResult(DbCommand Command, DbDataReader Reader) => new DBResultMySQL((MySqlDataReader)Reader, (MySqlCommand)Command);

        #region ExecuteRaw
        /// <summary>명령만 만든다 (트랜잭션 중이면 그 트랜잭션으로).</summary>
        public MySqlCommand Build(string SQLQuery, params DBParam[] param) { return (MySqlCommand)CreateCommand(SQLQuery, param); }
        public int ExecuteRawNonQuery(string SQLQuery, params DBParam[] param) => ExecuteNonQuery(SQLQuery, param);
        public Task<int> ExecuteRawNonQueryAsync(string SQLQuery, params DBParam[] param) => ExecuteNonQueryAsync(SQLQuery, param);
        #endregion

        public override string GetLastInsert(string Table) => "SELECT LAST_INSERT_ID()";
        public override string LastInsertSQL => "SELECT LAST_INSERT_ID()";
        // MySQL / MariaDB 는 글자 안의 역슬래시가 탈출 문자다
        public override string GetDBValue(object Value) => HS.Utils.DBUtils.GetDBString(Value, true);
        public override string GetResetAutoIncrease(string Table) => $"ALTER TABLE {Table} AUTO_INCREMENT=1";

        /// <summary>트랜잭션 없이 명령만 만든다 (옛 API — 새 코드는 CreateCommand).</summary>
        public static MySqlCommand CommandBuilder(MySqlConnection Connect, string SQLQuery, params DBParam[] Params)
        {
            var cmd = new MySqlCommand(SQLQuery, Connect);
            for (int i = 0; Params != null && i < Params.Length; i++) cmd.Parameters.Add(Params[i].ToParameter(cmd));
            return cmd;
        }
    }
}
