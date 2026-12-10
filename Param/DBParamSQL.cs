using System.Data;
using System.Data.Common;

namespace HS.Database.Param
{
    /// <summary>드라이버를 가리지 않는 매개변수 (어느 DBManager 에나 쓸 수 있다).</summary>
    public class DBParamSQL : DBParam
    {
        public DBParamSQL(string Name, object Value) : base(Name, Value) { }
        public DBParamSQL(string Name, object Value, DbType Type) : base(Name, Value) { this.Type = Type; }

        /// <summary>형식 (null 이면 드라이버가 값에서 정함). BLOB 은 DbType.Binary.</summary>
        public DbType? Type { get; set; }
        /// <summary>크기 (0 이면 드라이버가 정함). 출력 매개변수의 글자 / 바이트는 꼭 준다.</summary>
        public int Size { get; set; }
        /// <summary>방향 (기본 입력). 출력값은 실행 뒤 <see cref="OutputValue"/>.</summary>
        public ParameterDirection Direction { get; set; } = ParameterDirection.Input;

        /// <summary>마지막으로 만든 드라이버 매개변수.</summary>
        public DbParameter Parameter { get; private set; }
        /// <summary>실행 뒤의 값 (출력 / 입출력 매개변수). DBNull 은 null 로.</summary>
        public object OutputValue { get { var v = Parameter == null ? null : Parameter.Value; return v is System.DBNull ? null : v; } }

        public override DbParameter ToParameter(DbCommand Command)
        {
            var param = base.ToParameter(Command);
            if (Type != null) param.DbType = Type.Value;
            if (Size > 0) param.Size = Size;
            if (Direction != ParameterDirection.Input) param.Direction = Direction;
            Parameter = param;
            return param;
        }
    }
}
