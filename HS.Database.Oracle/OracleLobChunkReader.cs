using System;
using System.Collections;
using System.Data.Common;
using System.IO;
using System.Text;

namespace HS.Database.Result
{
    /// <summary>
    /// Oracle 10g 용: LOB 열을 조각 (DBMS_LOB.SUBSTR) 으로 나눠 읽는 질의의 결과를 원래 질의의 줄로 다시 묶는 읽개.
    /// 10g 에서는 드라이버가 LOB 열이 든 줄을 읽지 못하므로 (TTC Error) <see cref="Manager.DBManagerOracle"/> 가 질의를 바꿔 쓰고 이것으로 감싼다.
    /// 안쪽 질의의 열 순서: 원래 열 (LOB 은 길이 + 조각 두 열), 줄 번호, 조각 번호.
    /// </summary>
    internal sealed class OracleLobChunkReader : DbDataReader
    {
        /// <summary>열 종류: 보통 / BLOB / CLOB (NCLOB 포함).</summary>
        internal const int Plain = 0, Blob = 1, Clob = 2;

        readonly DbDataReader inner;
        readonly string[] names, typeNames;
        readonly Type[] types;
        readonly int[] kinds, ordinals;   // ordinals: 안쪽 읽개에서 그 열의 자리 (LOB 은 길이 열, 조각은 그 다음)
        readonly int rowOrdinal;
        readonly object[] values;
        bool pending, ended, hasRow;

        internal OracleLobChunkReader(DbDataReader Inner, string[] Names, string[] TypeNames, Type[] Types, int[] Kinds)
        {
            inner = Inner; names = Names; typeNames = TypeNames; types = Types; kinds = Kinds;
            ordinals = new int[Names.Length];
            int at = 0;
            for (int i = 0; i < Names.Length; i++) { ordinals[i] = at; at += Kinds[i] == Plain ? 1 : 2; }
            rowOrdinal = at;
            values = new object[Names.Length];
        }

        public override bool Read()
        {
            hasRow = false;
            if (ended) return false;
            if (!pending && !Next()) { ended = true; return false; }
            pending = false;

            // 지금 안쪽 읽개는 한 줄의 첫 조각에 있다
            object row = inner.GetValue(rowOrdinal);
            var blobs = new MemoryStream[names.Length];
            var clobs = new StringBuilder[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                if (kinds[i] == Plain) { values[i] = inner.GetValue(ordinals[i]); continue; }
                if (inner.IsDBNull(ordinals[i])) { values[i] = DBNull.Value; continue; }   // 길이가 NULL = LOB 이 NULL
                if (kinds[i] == Blob) blobs[i] = new MemoryStream(); else clobs[i] = new StringBuilder();
            }
            while (true)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    int chunk = ordinals[i] + 1;
                    if (blobs[i] != null && !inner.IsDBNull(chunk)) { var part = (byte[])inner.GetValue(chunk); blobs[i].Write(part, 0, part.Length); }
                    else if (clobs[i] != null && !inner.IsDBNull(chunk)) clobs[i].Append(inner.GetString(chunk));
                }
                if (!Next()) { ended = true; break; }
                if (!Equals(inner.GetValue(rowOrdinal), row)) { pending = true; break; }
            }
            for (int i = 0; i < names.Length; i++)
            {
                if (blobs[i] != null) values[i] = blobs[i].ToArray();
                else if (clobs[i] != null) values[i] = clobs[i].ToString();
            }
            return hasRow = true;
        }

        /// <summary>
        /// 안쪽 읽개의 다음 줄. CLOB 조각의 시작이 보충 문자 (UTF-16 두 단위, 이모지 등) 의 가운데에 걸리면
        /// 서버가 ORA-22831 을 내는데, SQL 로는 피할 수 없어 뜻을 알 수 있게 바꿔 던진다.
        /// </summary>
        bool Next()
        {
            try { return inner.Read(); }
            catch (DbException ex)
            {
                if (ex.Message == null || ex.Message.IndexOf("ORA-22831", StringComparison.Ordinal) < 0) throw;
                throw new NotSupportedException("Oracle 10g: CLOB 을 조각으로 읽는 중 보충 문자 (이모지 등) 가 조각 경계에 걸렸습니다. 이 값은 DBMS_LOB 를 쓰는 PL/SQL 로 직접 읽어야 합니다.", ex);
            }
        }

        object Value(int i) { if (!hasRow) throw new InvalidOperationException("읽은 줄이 없습니다"); return values[i]; }

        public override int FieldCount => names.Length;
        public override bool HasRows => inner.HasRows;
        public override bool IsClosed => inner.IsClosed;
        public override int Depth => 0;
        public override int RecordsAffected => inner.RecordsAffected;
        public override object this[int ordinal] => Value(ordinal);
        public override object this[string name] => Value(GetOrdinal(name));
        public override string GetName(int ordinal) => names[ordinal];
        public override string GetDataTypeName(int ordinal) => typeNames[ordinal];
        public override Type GetFieldType(int ordinal) => types[ordinal];
        public override int GetOrdinal(string name)
        {
            for (int i = 0; i < names.Length; i++) if (names[i] == name) return i;
            for (int i = 0; i < names.Length; i++) if (string.Equals(names[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            throw new IndexOutOfRangeException(name);
        }
        public override object GetValue(int ordinal) => Value(ordinal);
        public override int GetValues(object[] Values)
        {
            int count = Math.Min(Values.Length, names.Length);
            for (int i = 0; i < count; i++) Values[i] = Value(i);
            return count;
        }
        public override bool IsDBNull(int ordinal) { object v = Value(ordinal); return v == null || v is DBNull; }
        public override bool NextResult() => false;
        public override void Close() { inner.Close(); }
        protected override void Dispose(bool disposing) { if (disposing) inner.Dispose(); base.Dispose(disposing); }
        public override IEnumerator GetEnumerator() => new DbEnumerator(this, false);

        static readonly IFormatProvider inv = System.Globalization.CultureInfo.InvariantCulture;
        public override bool GetBoolean(int ordinal) => Convert.ToBoolean(Value(ordinal), inv);
        public override byte GetByte(int ordinal) => Convert.ToByte(Value(ordinal), inv);
        public override char GetChar(int ordinal) => Convert.ToChar(Value(ordinal), inv);
        public override DateTime GetDateTime(int ordinal) => Convert.ToDateTime(Value(ordinal), inv);
        public override decimal GetDecimal(int ordinal) => Convert.ToDecimal(Value(ordinal), inv);
        public override double GetDouble(int ordinal) => Convert.ToDouble(Value(ordinal), inv);
        public override float GetFloat(int ordinal) => Convert.ToSingle(Value(ordinal), inv);
        public override Guid GetGuid(int ordinal) { object v = Value(ordinal); return v is byte[] ? new Guid((byte[])v) : new Guid(Convert.ToString(v, inv)); }
        public override short GetInt16(int ordinal) => Convert.ToInt16(Value(ordinal), inv);
        public override int GetInt32(int ordinal) => Convert.ToInt32(Value(ordinal), inv);
        public override long GetInt64(int ordinal) => Convert.ToInt64(Value(ordinal), inv);
        public override string GetString(int ordinal) => (string)Value(ordinal);
        public override long GetBytes(int ordinal, long dataOffset, byte[] buffer, int bufferOffset, int length)
        {
            var data = (byte[])Value(ordinal);
            if (buffer == null) return data.Length;
            int count = (int)Math.Max(0, Math.Min(length, data.Length - dataOffset));
            Array.Copy(data, dataOffset, buffer, bufferOffset, count);
            return count;
        }
        public override long GetChars(int ordinal, long dataOffset, char[] buffer, int bufferOffset, int length)
        {
            var text = (string)Value(ordinal);
            if (buffer == null) return text.Length;
            int count = (int)Math.Max(0, Math.Min(length, text.Length - dataOffset));
            text.CopyTo((int)dataOffset, buffer, bufferOffset, count);
            return count;
        }
    }
}
