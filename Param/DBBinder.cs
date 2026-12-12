using HS.Database.Param;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace HS.Database
{
    /// <summary><see cref="DBBinder.Bind"/> 의 결과: 실제로 실행할 SQL 과 매개변수.</summary>
    public sealed class DBBound
    {
        public DBBound(string SQL, DBParam[] Params) { this.SQL = SQL; this.Params = Params; }
        public string SQL { get; private set; }
        /// <summary>없으면 null.</summary>
        public DBParam[] Params { get; private set; }
    }

    /// <summary>
    /// 객체의 속성을 SQL 매개변수로 묶는다 (Dapper 처럼) — <see cref="DBManager"/> 의 object 를 받는 메서드들이 쓴다.
    /// <code>db.Query&lt;User&gt;("SELECT * FROM users WHERE age &gt;= @age AND kind IN @kinds", new { age = 20, kinds = new[] { 1, 2 } })</code>
    /// <para>- 받는 것: 익명 형식 / 아무 객체 (공개 속성 · 필드), IDictionary (이름 → 값), DBParam 하나 · 배열 · 목록 (그대로 넘김).</para>
    /// <para>- SQL 의 "@이름" 과 ":이름" 을 모두 알아보고 그 DB 의 접두어 (<see cref="DBDialect.StatementPrefix"/>) 로 바꾼다 — 한 SQL 을 여러 DB 에 쓸 수 있다.
    ///   글자 값 ('...'), 따옴표 이름 ("..." / `...` / [...]), 주석 안과 "@@변수", "::형식" 은 건드리지 않는다.</para>
    /// <para>- 값이 목록이면 (글자 / byte[] 는 빼고) 자리를 (@이름0, @이름1 ...) 로 펼친다. 빈 목록은 (NULL) — 어느 값과도 같지 않다.</para>
    /// <para>- SQL 에 나오지 않는 속성은 보내지 않는다. enum 은 수로 보낸다. 값이 <see cref="DBParamSQL"/> 이면 그 형식 · 크기로 (NULL 인 BLOB 처럼 형식이 필요할 때).</para>
    /// </summary>
    public static class DBBinder
    {
        public static DBBound Bind(DBDialect Dialect, string SQL, object Param)
        {
            if (Param == null) return new DBBound(SQL, null);
            if (Param is DBParam) return new DBBound(SQL, new[] { (DBParam)Param });
            if (Param is DBParam[]) return new DBBound(SQL, (DBParam[])Param);
            if (Param is IEnumerable<DBParam>) return new DBBound(SQL, new List<DBParam>((IEnumerable<DBParam>)Param).ToArray());

            var values = Values(Param);
            char prefix = Dialect == null || Dialect.StatementPrefix == '\0' ? '@' : Dialect.StatementPrefix;
            var list = new List<DBParam>();
            var done = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // 이름 → SQL 에 넣을 글자
            var sb = new StringBuilder(SQL.Length + 16);

            int i = 0, n = SQL.Length;
            while (i < n)
            {
                char c = SQL[i];
                // 글자 값 / 따옴표 이름: 닫는 따옴표까지 그대로 ('' 처럼 겹친 것은 안에 든 따옴표)
                if (c == '\'' || c == '"' || c == '`')
                {
                    int j = i + 1;
                    while (j < n) { if (SQL[j] == c) { if (j + 1 < n && SQL[j + 1] == c) j += 2; else break; } else j++; }
                    j = Math.Min(j + 1, n);
                    sb.Append(SQL, i, j - i); i = j; continue;
                }
                if (c == '[') // SQL Server 의 [이름]
                {
                    int j = SQL.IndexOf(']', i + 1);
                    if (j > 0 && j - i < 130 && SQL.IndexOf('\n', i, j - i) < 0) { sb.Append(SQL, i, j + 1 - i); i = j + 1; continue; }
                }
                if (c == '-' && i + 1 < n && SQL[i + 1] == '-')
                {
                    int j = SQL.IndexOf('\n', i); if (j < 0) j = n;
                    sb.Append(SQL, i, j - i); i = j; continue;
                }
                if (c == '/' && i + 1 < n && SQL[i + 1] == '*')
                {
                    int j = SQL.IndexOf("*/", i + 2, StringComparison.Ordinal); j = j < 0 ? n : j + 2;
                    sb.Append(SQL, i, j - i); i = j; continue;
                }
                if ((c == '@' || c == ':' || c == prefix) && i + 1 < n && IsNameStart(SQL[i + 1]) && !(i > 0 && (SQL[i - 1] == c || IsNamePart(SQL[i - 1]))))
                {
                    int j = i + 1;
                    while (j < n && IsNamePart(SQL[j])) j++;
                    string name = SQL.Substring(i + 1, j - i - 1);
                    object value;
                    if (values.TryGetValue(name, out value))
                    {
                        string text;
                        if (!done.TryGetValue(name, out text))
                        {
                            text = Add(list, prefix, name, value);
                            done[name] = text;
                        }
                        sb.Append(text); i = j; continue;
                    }
                }
                sb.Append(c); i++;
            }
            return new DBBound(sb.ToString(), list.Count == 0 ? null : list.ToArray());
        }

        static bool IsNameStart(char c) { return char.IsLetter(c) || c == '_'; }
        static bool IsNamePart(char c) { return char.IsLetterOrDigit(c) || c == '_'; }

        /// <summary>매개변수를 넣고 SQL 에 쓸 글자를 돌려준다.</summary>
        static string Add(List<DBParam> List, char Prefix, string Name, object Value)
        {
            if (Value is IEnumerable && !(Value is string) && !(Value is byte[]))
            {
                var sb = new StringBuilder("(");
                int k = 0;
                foreach (object item in (IEnumerable)Value)
                {
                    string key = Prefix + Name + k.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    List.Add(One(key, item));
                    if (k > 0) sb.Append(", ");
                    sb.Append(key);
                    k++;
                }
                if (k == 0) sb.Append("NULL");
                return sb.Append(')').ToString();
            }
            List.Add(One(Prefix + Name, Value));
            return Prefix + Name;
        }

        static DBParam One(string Key, object Value)
        {
            var typed = Value as DBParamSQL;
            if (typed != null)
            {
                var copy = typed.Type != null ? new DBParamSQL(Key, Plain(typed.Value), typed.Type.Value) : new DBParamSQL(Key, Plain(typed.Value));
                copy.Size = typed.Size;
                return copy;
            }
            return new DBParamSQL(Key, Plain(Value));
        }
        /// <summary>enum → 수 (드라이버가 enum 을 모르는 경우가 많다).</summary>
        static object Plain(object Value)
        {
            if (Value != null && Value.GetType().IsEnum) return Convert.ChangeType(Value, Enum.GetUnderlyingType(Value.GetType()), System.Globalization.CultureInfo.InvariantCulture);
            return Value;
        }

        /// <summary>객체 → 이름 (접두어 없이, 대소문자 구분 안 함) → 값.</summary>
        static Dictionary<string, object> Values(object Param)
        {
            var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            var type = Param.GetType();
            if (Param is string || type.IsPrimitive || type.IsEnum || Param is decimal || Param is DateTime || Param is Guid)
                throw new ArgumentException("매개변수는 속성이 있는 객체 (new { 이름 = 값 }), IDictionary, DBParam 으로 줍니다 — 값 하나는 받지 않습니다: " + type.Name);

            var generic = Param as IDictionary<string, object>;
            if (generic != null) { foreach (var pair in generic) values[Trim(pair.Key)] = pair.Value; return values; }
            var plain = Param as IDictionary;
            if (plain != null) { foreach (DictionaryEntry pair in plain) values[Trim(Convert.ToString(pair.Key))] = pair.Value; return values; }

            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                if (property.CanRead && property.GetIndexParameters().Length == 0) values[property.Name] = property.GetValue(Param, null);
            foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                values[field.Name] = field.GetValue(Param);
            return values;
        }
        static string Trim(string Key) { return string.IsNullOrEmpty(Key) ? Key : Key.TrimStart('@', ':', '?', '$'); }
    }
}
