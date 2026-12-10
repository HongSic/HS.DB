using System;
using System.Collections;
using System.Collections.Generic;

namespace HS.Database.Result
{
    public abstract class DBResult : IEnumerator<object[]>, IDisposable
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

        #region 형식 있는 읽기
        public virtual bool IsNull(int Index) { var v = this[Index]; return v == null || v is DBNull; }
        public virtual bool IsNull(string Column) { var v = this[Column]; return v == null || v is DBNull; }
        /// <summary>지금 행의 값을 T 로 (NULL 이면 T 의 기본값, 형식이 다르면 바꿔서).</summary>
        public virtual T Get<T>(int Index) { return Convert<T>(this[Index]); }
        public virtual T Get<T>(string Column) { return Convert<T>(this[Column]); }
        public virtual T Get<T>(int Index, T Default) { return IsNull(Index) ? Default : Convert<T>(this[Index]); }
        public virtual T Get<T>(string Column, T Default) { return IsNull(Column) ? Default : Convert<T>(this[Column]); }

        protected static T Convert<T>(object Value)
        {
            if (Value == null || Value is DBNull) return default(T);
            if (Value is T) return (T)Value;
            var type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
            if (type.IsEnum) return (T)Enum.ToObject(type, Value);
            if (type == typeof(Guid)) return (T)(object)(Value is byte[] ? new Guid((byte[])Value) : new Guid(Value.ToString()));
            return (T)System.Convert.ChangeType(Value, type, System.Globalization.CultureInfo.InvariantCulture);
        }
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
