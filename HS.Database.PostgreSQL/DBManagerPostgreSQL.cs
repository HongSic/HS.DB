using HS.Database.Connection;
using System;
using System.Data;
using System.Data.Common;

namespace HS.Database.Manager
{
    public class DBManagerPostgreSQL : DBManagerSQL
    {
        public override DBDialect Dialect => DBDialectPostgreSQL.Instance;

        internal DBManagerPostgreSQL(DBConnectionPostgreSQL Connector) : base(Connector) { }

        /// <summary>
        /// Npgsql 은 DbType.DateTime 을 "시간대 있는 시각" (timestamptz) 으로 보내고, 그 형식에는 UTC 값만 받는다.
        /// 그래서 UTC 가 아닌 날짜는 "시간대 없는 시각" (DbType.DateTime2 = timestamp) 으로 바꿔 보낸다 — 다른 DB 처럼 값이 그대로 들어간다.
        /// </summary>
        public override DbCommand CreateCommand(string SQLQuery, params DBParam[] Params)
        {
            var cmd = base.CreateCommand(SQLQuery, Params);
            foreach (DbParameter param in cmd.Parameters)
                if (param.DbType == DbType.DateTime && !(param.Value is DateTime && ((DateTime)param.Value).Kind == DateTimeKind.Utc))
                    param.DbType = DbType.DateTime2;
            return cmd;
        }
    }
}
