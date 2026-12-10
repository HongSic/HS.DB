using HS.Database.Manager;
using HS.Database.Result;
using System;
using System.Data;
using System.Data.Common;
#if !NET20
using System.Threading;
using System.Threading.Tasks;
#endif

namespace HS.Database.Command
{
    /// <summary>ADO.NET (<see cref="DbCommand"/>) 드라이버를 쓰는 준비된 명령 (드라이버를 가리지 않음).</summary>
    public class DBCommandSQL : DBCommand
    {
        public DBManagerSQL ManagerSQL { get; private set; }
        public DbCommand DbCommand { get; private set; }

        public DBCommandSQL(DBManagerSQL Manager, string SQLQuery)
        {
            ManagerSQL = Manager;
            DbCommand = Manager.CreateCommand(SQLQuery);
        }

        public override string SQLQuery => DbCommand.CommandText;
        public override CommandType CommandType { get { return DbCommand.CommandType; } set { DbCommand.CommandType = value; } }

        public override int CommandTimeout { get { return DbCommand.CommandTimeout; } set { DbCommand.CommandTimeout = value; } }
        public override void Cancel() { DbCommand.Cancel(); }

        public override DBCommand Add(DBParam Param) { DbCommand.Parameters.Add(Param.ToParameter(DbCommand)); return this; }
        /// <summary>드라이버의 매개변수 객체를 그대로 넣는다.</summary>
        public override DBCommand Add(object Value) { DbCommand.Parameters.Add(Value); return this; }
        public override DBCommand Add(string Key, object Value)
        {
            var param = DbCommand.CreateParameter();
            param.ParameterName = Key;
            param.Value = Value ?? DBNull.Value;
            DbCommand.Parameters.Add(param);
            return this;
        }

        // 결과가 명령을 가지고 있다가 닫을 때 같이 닫는다
        public override DBResult Execute() { return ManagerSQL.CreateResult(DbCommand, DbCommand.ExecuteReader()); }
#if !NET20
        public override async Task<DBResult> ExecuteAsync() { return ManagerSQL.CreateResult(DbCommand, await DbCommand.ExecuteReaderAsync().ConfigureAwait(false)); }
#endif

        public override int ExecuteNonQuery() { using (DbCommand) return DbCommand.ExecuteNonQuery(); }
#if !NET20
        public override async Task<int> ExecuteNonQueryAsync() { using (DbCommand) return await DbCommand.ExecuteNonQueryAsync().ConfigureAwait(false); }
#endif

        public override object ExecuteOnce() { using (DbCommand) return DbCommand.ExecuteScalar(); }
#if !NET20
        public override async Task<object> ExecuteOnceAsync() { using (DbCommand) return await DbCommand.ExecuteScalarAsync().ConfigureAwait(false); }
#endif

#if !NET20
        public override async Task<DBResult> ExecuteAsync(CancellationToken Cancel) { return ManagerSQL.CreateResult(DbCommand, await DbCommand.ExecuteReaderAsync(Cancel).ConfigureAwait(false)); }
        public override async Task<int> ExecuteNonQueryAsync(CancellationToken Cancel) { using (DbCommand) return await DbCommand.ExecuteNonQueryAsync(Cancel).ConfigureAwait(false); }
        public override async Task<object> ExecuteOnceAsync(CancellationToken Cancel) { using (DbCommand) return await DbCommand.ExecuteScalarAsync(Cancel).ConfigureAwait(false); }
#endif

        public override void Dispose() { DbCommand.Dispose(); }
    }
}
