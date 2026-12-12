using System;
using System.Collections;
using System.Collections.Generic;

namespace HS.Database.Result
{
    /// <summary>
    /// 질의 결과. 한 줄씩 앞으로만 읽는다.
    /// <code>foreach (var row in result) row.Get&lt;int&gt;("id")</code> — row 는 결과 자신이고 지금 줄을 가리킨다.
    /// </summary>
    public abstract class DBResult : IEnumerator<object[]>, IEnumerable<DBResult>, IDisposable
    {
        int _Offset = -1;

        public abstract object this[string Column] { get; }
        public abstract object this[int Index] { get; }

        public abstract DBColumn[] Columns { get; }
        public abstract int ColumnsCount { get; }
        public abstract bool HasRows { get; }
        public virtual int Offset { get { return _Offset; } protected set { _Offset = value; } }

        //public abstract int Count { get; }

        //public abstract bool Exist(string Column);

        #region IEnumerator 구현
        object IEnumerator.Current { get { return Current; } }
        public abstract object[] Current { get; }
        public abstract bool MoveNext();
        public abstract void Reset();
        public abstract void Dispose();
        #endregion

        public virtual object GetCurrent(int Index)
        {
            if(HasRows && ColumnsCount > 0)
            {
                if (Offset < 0) MoveNext();
                return Current[Index];
            }
            return null;
        }

        /// <summary>
        /// 다음 결과 묶음으로 (명령 하나에 SELECT 가 여럿일 때 — DbDataReader.NextResult). 더 없으면 false.
        /// 넘어가면 <see cref="Columns"/> 가 새 묶음의 것으로 바뀐다. 지원하지 않는 결과는 늘 false.
        /// </summary>
        public virtual bool NextResult() { return false; }

        #region foreach
        public IEnumerator<DBResult> GetEnumerator() { while (MoveNext()) yield return this; }
        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
        /// <summary>다음 줄로 (MoveNext 와 같다).</summary>
        public bool Read() { return MoveNext(); }
        #endregion

        #region 형식 있는 읽기
        public virtual bool IsNull(int Index) { var v = this[Index]; return v == null || v is DBNull; }
        public virtual bool IsNull(string Column) { var v = this[Column]; return v == null || v is DBNull; }
        /// <summary>지금 행의 값을 T 로 (NULL 이면 T 의 기본값, 형식이 다르면 바꿔서).</summary>
        public virtual T Get<T>(int Index) { return ConvertTo<T>(this[Index]); }
        public virtual T Get<T>(string Column) { return ConvertTo<T>(this[Column]); }
        public virtual T Get<T>(int Index, T Default) { return IsNull(Index) ? Default : ConvertTo<T>(this[Index]); }
        public virtual T Get<T>(string Column, T Default) { return IsNull(Column) ? Default : ConvertTo<T>(this[Column]); }

        public static T ConvertTo<T>(object Value)
        {
            if (Value == null || Value is DBNull) return default(T);
            if (Value is T) return (T)Value;
            return (T)ConvertTo(Value, typeof(T));
        }
        /// <summary>
        /// DB 값을 Type 으로 (NULL 이면 그 형식의 기본값). 드라이버마다 다른 형식을 맞춘다
        /// — 수 ↔ 수 / bool, 수 · 글자 → enum, 글자 · byte[] → Guid, 글자 → TimeSpan, DateTime → DateTimeOffset, "Y" / "N" → bool.
        /// </summary>
        public static object ConvertTo(object Value, Type Type)
        {
            var type = Nullable.GetUnderlyingType(Type) ?? Type;
            if (Value == null || Value is DBNull) return type == Type && Type.IsValueType ? Activator.CreateInstance(Type) : null;
            if (type.IsInstanceOfType(Value)) return Value;
            var invariant = System.Globalization.CultureInfo.InvariantCulture;
            if (type.IsEnum)
            {
                if (Value is string) return Enum.Parse(type, ((string)Value).Trim(), true);
                return Enum.ToObject(type, System.Convert.ChangeType(Value, Enum.GetUnderlyingType(type), invariant)); // Oracle 의 수는 decimal 로 온다
            }
            if (type == typeof(Guid)) return Value is byte[] ? new Guid((byte[])Value) : new Guid(Value.ToString());
            if (type == typeof(TimeSpan) && Value is string) return TimeSpan.Parse((string)Value);
            if (type == typeof(DateTimeOffset) && Value is DateTime) return new DateTimeOffset((DateTime)Value);
            if (type == typeof(DateTime) && Value is DateTimeOffset) return ((DateTimeOffset)Value).DateTime;
            if (type == typeof(bool) && Value is string)
            {
                string text = ((string)Value).Trim();
                if (text == "1" || string.Equals(text, "Y", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "T", StringComparison.OrdinalIgnoreCase)) return true;
                if (text == "0" || text.Length == 0 || string.Equals(text, "N", StringComparison.OrdinalIgnoreCase) || string.Equals(text, "F", StringComparison.OrdinalIgnoreCase)) return false;
            }
            if (type == typeof(string) && !(Value is IConvertible)) return Value.ToString();
            return System.Convert.ChangeType(Value, type, invariant);
        }
        #endregion

        #region ADO.NET (DbDataReader) 와 같은 이름
        /// <summary>열 수 (<see cref="ColumnsCount"/> 와 같다).</summary>
        public int FieldCount { get { return ColumnsCount; } }
        public string GetName(int Index) { return Columns[Index].Name; }
        /// <summary>열 이름 → 번호 (대소문자 구분 안 함). 없으면 IndexOutOfRangeException.</summary>
        public int GetOrdinal(string Column)
        {
            int index = ColumnIndex(Column);
            if (index < 0) throw new IndexOutOfRangeException(Column);
            return index;
        }
        public object GetValue(int Index) { return this[Index]; }
        public bool IsDBNull(int Index) { return IsNull(Index); }
        public bool GetBoolean(int Index) { return Get<bool>(Index); }
        public byte GetByte(int Index) { return Get<byte>(Index); }
        public short GetInt16(int Index) { return Get<short>(Index); }
        public int GetInt32(int Index) { return Get<int>(Index); }
        public long GetInt64(int Index) { return Get<long>(Index); }
        public float GetFloat(int Index) { return Get<float>(Index); }
        public double GetDouble(int Index) { return Get<double>(Index); }
        public decimal GetDecimal(int Index) { return Get<decimal>(Index); }
        public string GetString(int Index) { return Get<string>(Index); }
        public DateTime GetDateTime(int Index) { return Get<DateTime>(Index); }
        public Guid GetGuid(int Index) { return Get<Guid>(Index); }
        /// <summary>바이너리 열 전체 (DbDataReader.GetBytes 와 달리 통째로).</summary>
        public byte[] GetBytes(int Index) { return Get<byte[]>(Index); }
        #endregion

        public virtual bool ColumnExist(string Column, bool MatchCase = false) { return ColumnIndex(Column, MatchCase) > -1; }
        public virtual DBColumn ColumnFromName(string Column, bool MatchCase = false) 
        {
            int index = ColumnIndex(Column, MatchCase);
            return index > -1 ? Columns[index] : null;
        }

        public virtual int ColumnIndex(string Column, bool MatchCase = false)
        {
            if (ColumnsCount > 0)
            {
                for (int i = 0; i < ColumnsCount; i++)
                {
                    if ((MatchCase && Columns[i].Name == Column) ||
                        Columns[i].Name.ToLower() == Column.ToLower()) return i;
                }
            }

            return -1;
        }
    }
}
