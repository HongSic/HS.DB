using HS.DB.Command;
using HS.DB.Connection;
using HS.DB.Result;
using MySql.Data.MySqlClient;
using System.Data.Common;
using System.Threading.Tasks;

namespace HS.DB.Manager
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

        #region ExcuteRaw
        /// <summary>명령만 만든다 (트랜잭션 중이면 그 트랜잭션으로).</summary>
        public MySqlCommand Build(string SQLQuery, params DBParam[] param) { return (MySqlCommand)CreateCommand(SQLQuery, param); }
        public int ExcuteRawNonQuery(string SQLQuery, params DBParam[] param) => ExcuteNonQuery(SQLQuery, param);
        public Task<int> ExcuteRawNonQueryAsync(string SQLQuery, params DBParam[] param) => ExcuteNonQueryAsync(SQLQuery, param);
        #endregion

        public override string GetLastInsert(string Table) => "SELECT LAST_INSERT_ID()";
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
