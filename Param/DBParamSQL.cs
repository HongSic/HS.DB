using System.Data;
using System.Data.Common;

namespace HS.DB.Param
{
    /// <summary>드라이버를 가리지 않는 매개변수 (어느 DBManager 에나 쓸 수 있다).</summary>
    public class DBParamSQL : DBParam
    {
        public DBParamSQL(string Name, object Value) : base(Name, Value) { }
        public DBParamSQL(string Name, object Value, DbType Type) : base(Name, Value) { this.Type = Type; }

        /// <summary>형식 (null 이면 드라이버가 값에서 정함).</summary>
        public DbType? Type { get; private set; }

        public override DbParameter ToParameter(DbCommand Command)
        {
            var param = base.ToParameter(Command);
            if (Type != null) param.DbType = Type.Value;
            return param;
        }
    }
}
