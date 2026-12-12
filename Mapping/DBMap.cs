using HS.Database.Extension.Attributes;
using HS.Database.Result;
using System;
using System.Collections.Generic;
using System.Reflection;

namespace HS.Database
{
    /// <summary>
    /// 결과의 줄을 객체로 바꾸는 변환기를 만든다 (Dapper 의 Query&lt;T&gt; 처럼) — <see cref="DBManager.Query{T}(string, object)"/> 가 쓴다.
    /// <para>- 값 하나짜리 형식 (수, 글자, 날짜, Guid, enum, byte[] ...) 은 첫 칸.</para>
    /// <para>- object / Dictionary&lt;string, object&gt; 는 열 이름 → 값 (이름은 대소문자 구분 안 함), object[] 는 줄 그대로.</para>
    /// <para>- 그 밖의 클래스 / 구조체는 열 이름과 같은 속성 · 필드에 넣는다. 이름은 대소문자와 밑줄을 무시한다 (user_name → UserName).
    ///   짝이 없는 열은 버리고, NULL 은 건너뛴다 (기본값 그대로). 매개변수 없는 생성자가 없으면 생성자 인수 이름으로 맞춘다.
    ///   <see cref="SQLColumnAttribute"/> 로 열 이름을 적어 둔 속성 · 필드는 그 이름으로도 받는다.</para>
    /// </summary>
    public static class DBMap
    {
        sealed class Member
        {
            public Type Type;
            public PropertyInfo Property;
            public FieldInfo Field;
            public void Set(object Target, object Value)
            {
                if (Property != null) Property.SetValue(Target, Value, null);
                else Field.SetValue(Target, Value);
            }
        }

        static readonly object Gate = new object();
        static readonly Dictionary<Type, Dictionary<string, Member>> Members = new Dictionary<Type, Dictionary<string, Member>>();

        /// <summary>이름 맞추기용: 밑줄 · 빈칸을 빼고 소문자로.</summary>
        public static string Normalize(string Name)
        {
            if (Name == null) return "";
            var sb = new System.Text.StringBuilder(Name.Length);
            for (int i = 0; i < Name.Length; i++)
                if (Name[i] != '_' && Name[i] != ' ') sb.Append(char.ToLowerInvariant(Name[i]));
            return sb.ToString();
        }

        /// <summary>값 하나로 읽는 형식인지 (첫 칸만 씀).</summary>
        public static bool IsSimple(Type Type)
        {
            var type = Nullable.GetUnderlyingType(Type) ?? Type;
            return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal) || type == typeof(DateTime) || type == typeof(DateTimeOffset)
                || type == typeof(TimeSpan) || type == typeof(Guid) || type == typeof(byte[]);
        }

        static Dictionary<string, Member> MembersOf(Type Type)
        {
            lock (Gate)
            {
                Dictionary<string, Member> map;
                if (Members.TryGetValue(Type, out map)) return map;
                map = new Dictionary<string, Member>();
                foreach (var field in Type.GetFields(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (field.IsInitOnly) continue;
                    var member = new Member { Type = field.FieldType, Field = field };
                    map[Normalize(field.Name)] = member;
                    AddColumnName(map, field, member);
                }
                foreach (var property in Type.GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
                {
                    // 읽기는 공개이고 쓰기는 있기만 하면 됨 (private set 도) — 인덱서는 뺌
                    if (property.GetIndexParameters().Length > 0 || property.GetSetMethod(true) == null) continue;
                    var getter = property.GetGetMethod(false);
                    if (getter == null) continue;
                    var member = new Member { Type = property.PropertyType, Property = property };
                    map[Normalize(property.Name)] = member;
                    AddColumnName(map, property, member);
                }
                Members[Type] = map;
                return map;
            }
        }

        /// <summary>[SQLColumn("열 이름")] 이 있으면 그 이름으로도.</summary>
        static void AddColumnName(Dictionary<string, Member> Map, MemberInfo Info, Member Member)
        {
            foreach (SQLColumnAttribute column in Info.GetCustomAttributes(typeof(SQLColumnAttribute), true))
                if (!string.IsNullOrEmpty(column.Name)) Map[Normalize(column.Name)] = Member;
        }

        /// <summary>이 결과의 열 구성에 맞춘 변환기 (결과 하나에 한 번 만들어 줄마다 부른다).</summary>
        public static DBRowMapper<T> For<T>(DBResult Result) { return For<T>(Result, 0, Result.ColumnsCount, false); }

        /// <summary>
        /// 열의 한 구간 (Start 부터 Count 개) 만으로 만드는 변환기 — 한 줄을 여러 객체로 나눠 담을 때 쓴다.
        /// </summary>
        /// <param name="NullWhenEmpty">구간의 값이 모두 NULL 이면 객체를 만들지 않고 기본값 (null) 을 준다 (LEFT JOIN 의 짝 없는 쪽).</param>
        public static DBRowMapper<T> For<T>(DBResult Result, int Start, int Count, bool NullWhenEmpty)
        {
            var inner = Build<T>(Result, Start, Count);
            if (!NullWhenEmpty) return inner;
            int end = Start + Count;
            return row =>
            {
                for (int i = Start; i < end; i++) { var v = row[i]; if (v != null && !(v is DBNull)) return inner(row); }
                return default(T);
            };
        }

        static DBRowMapper<T> Build<T>(DBResult Result, int start, int count)
        {
            var type = typeof(T);
            if (IsSimple(type)) return row => row.Get<T>(start);

            var all = Result.Columns;
            var columns = new DBColumn[count];
            Array.Copy(all, start, columns, 0, count);
            if (type == typeof(object[])) return row => { var part = new object[count]; Array.Copy(row.Current, start, part, 0, count); return (T)(object)part; };
            if (type == typeof(object) || type == typeof(Dictionary<string, object>) || type == typeof(IDictionary<string, object>))
            {
                return row =>
                {
                    var dict = new Dictionary<string, object>(count, StringComparer.OrdinalIgnoreCase);
                    for (int i = 0; i < count; i++) { var v = row[start + i]; dict[columns[i].Name] = v is DBNull ? null : v; }
                    return (T)(object)dict;
                };
            }

            ConstructorInfo ctor = type.IsValueType ? null : type.GetConstructor(Type.EmptyTypes);
            if (type.IsValueType || ctor != null)
            {
                var members = MembersOf(type);
                var plan = new Member[count];
                for (int i = 0; i < count; i++) members.TryGetValue(Normalize(columns[i].Name), out plan[i]);
                return row =>
                {
                    object target = Activator.CreateInstance(type);
                    for (int i = 0; i < plan.Length; i++)
                    {
                        if (plan[i] == null) continue;
                        var v = row[start + i];
                        if (v == null || v is DBNull) continue;
                        try { plan[i].Set(target, DBResult.ConvertTo(v, plan[i].Type)); }
                        catch (Exception ex) when (!(ex is InvalidCastException && ex.Data.Contains("HS.Column")))
                        {
                            var error = new InvalidCastException(string.Format("열 {0} ({1}) 의 값을 {2}.{3} ({4}) 에 넣을 수 없습니다: {5}", columns[i].Name, v.GetType().Name, type.Name, plan[i].Property != null ? plan[i].Property.Name : plan[i].Field.Name, plan[i].Type.Name, ex.Message), ex);
                            error.Data["HS.Column"] = columns[i].Name;
                            throw error;
                        }
                    }
                    return (T)target;
                };
            }

            // 매개변수 없는 생성자가 없음: 인수가 가장 많은 공개 생성자에 이름으로 맞춘다 (바꿀 수 없는 클래스)
            ConstructorInfo best = null;
            foreach (var c in type.GetConstructors())
                if (best == null || c.GetParameters().Length > best.GetParameters().Length) best = c;
            if (best == null) throw new NotSupportedException("이 형식으로는 읽을 수 없습니다 (공개 생성자가 없음): " + type.FullName);
            var args = best.GetParameters();
            var from = new int[args.Length];
            for (int a = 0; a < args.Length; a++)
            {
                from[a] = -1;
                string name = Normalize(args[a].Name);
                for (int i = 0; i < count; i++)
                    if (Normalize(columns[i].Name) == name) { from[a] = i; break; }
            }
            return row =>
            {
                var values = new object[args.Length];
                for (int a = 0; a < args.Length; a++) values[a] = DBResult.ConvertTo(from[a] < 0 ? null : row[start + from[a]], args[a].ParameterType);
                return (T)best.Invoke(values);
            };
        }
    }
}
