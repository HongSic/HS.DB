using HS.Database;
using HS.Database.Connection;
using HS.Database.Param;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace HS.Database.Tests
{
    /// <summary>객체로 매개변수 주기 (DBBinder), 줄을 객체로 읽기 (DBMap), ADO.NET 과 같은 이름 — SQLite 메모리 DB 로.</summary>
    public class MappingTests
    {
        public enum Kind { None = 0, Staff = 1, Guest = 2 }

        public class Person
        {
            public long Id { get; set; }
            public string UserName { get; set; }          // user_name
            public int Age;                                // 필드
            public Kind Kind { get; set; }                 // 수 → enum
            public double? Score { get; set; }             // NULL → null
            public DateTime JoinedAt { get; private set; } // private set
            public byte[] Data { get; set; }
            public string NotAColumn { get; set; } = "그대로";
        }

        public class Fixed // 매개변수 없는 생성자가 없음
        {
            public Fixed(long id, string userName, int? age) { Id = id; UserName = userName; Age = age; }
            public long Id { get; }
            public string UserName { get; }
            public int? Age { get; }
        }

        public struct Pair { public long Id; public string UserName; }

        static async Task<DBManager> OpenAsync()
        {
            var m = await DBConnectionSQLite.ConnectAsync(":memory:");
            m.ExecuteNonQuery("CREATE TABLE people (id INTEGER PRIMARY KEY, user_name TEXT, age INTEGER, kind INTEGER, score REAL, joined_at TEXT, data BLOB)");
            return m;
        }

        const string Insert = "INSERT INTO people (user_name, age, kind, score, joined_at, data) VALUES (@name, @age, @kind, @score, @joinedAt, @data)";

        static void Fill(DBManager m)
        {
            Assert.Equal(1, m.ExecuteNonQuery(Insert, new { name = "kim", age = 30, kind = Kind.Staff, score = 1.5, joinedAt = new DateTime(2026, 1, 2, 3, 4, 5), data = new byte[] { 1, 2, 3 } }));
            // 형식이 필요한 NULL 은 DBParamSQL 로, 이름 → 값 사전도 됨
            m.ExecuteNonQuery(Insert, new Dictionary<string, object> { { "name", "O'Brien 한글" }, { "@age", 41 }, { "kind", 2 }, { "score", null }, { "joinedAt", new DateTime(2026, 2, 1) }, { "data", new DBParamSQL(null, null, DbType.Binary) } });
            Assert.Equal(3L, Convert.ToInt64(m.ExecuteInsert(Insert, new { name = "lee", age = 19, kind = Kind.Guest, score = 3.0, joinedAt = new DateTime(2026, 3, 1), data = (byte[])null, unused = "SQL 에 없는 것은 안 보냄" })));
        }

        [Fact]
        public async Task 객체_매개변수와_객체로_읽기()
        {
            using (var m = await OpenAsync())
            {
                Fill(m);

                var all = m.Query<Person>("SELECT * FROM people ORDER BY id");
                Assert.Equal(3, all.Count);
                Assert.Equal(1, all[0].Id);
                Assert.Equal("kim", all[0].UserName);
                Assert.Equal(30, all[0].Age);
                Assert.Equal(Kind.Staff, all[0].Kind);
                Assert.Equal(1.5, all[0].Score);
                Assert.Equal(new DateTime(2026, 1, 2, 3, 4, 5), all[0].JoinedAt);
                Assert.Equal(new byte[] { 1, 2, 3 }, all[0].Data);
                Assert.Equal("그대로", all[0].NotAColumn);
                Assert.Equal("O'Brien 한글", all[1].UserName);
                Assert.Null(all[1].Score);
                Assert.Null(all[1].Data);
                Assert.Equal(Kind.Guest, all[2].Kind);

                // 값 하나짜리 형식은 첫 칸, 사전, 구조체, 생성자로 만드는 클래스
                Assert.Equal(new[] { "kim", "lee" }, m.Query<string>("SELECT user_name FROM people WHERE age <= @max ORDER BY user_name", new { max = 30 }));
                Assert.Equal(new[] { 30, 41 }, m.Query<int>("SELECT age FROM people WHERE kind IN @kinds OR user_name = @name ORDER BY age", new { kinds = new[] { Kind.Staff }, name = "O'Brien 한글" }));
                var dict = m.QueryFirst<Dictionary<string, object>>("SELECT id, user_name, score FROM people WHERE id = @id", new { id = 2 });
                Assert.Equal("O'Brien 한글", dict["USER_NAME"]);
                Assert.Null(dict["score"]);
                Assert.Equal("lee", m.QuerySingle<Pair>("SELECT id, user_name FROM people WHERE id = @id", new { id = 3 }).UserName);
                var fixedOne = m.QuerySingle<Fixed>("SELECT id, user_name FROM people WHERE id = :id", new { id = 1 }); // ":이름" 도 알아봄
                Assert.Equal("kim", fixedOne.UserName);
                Assert.Null(fixedOne.Age);

                // 목록 펼치기 (빈 목록은 아무것도 안 맞음), 같은 이름 두 번
                Assert.Equal(new long[] { 1, 3 }, m.Query<long>("SELECT id FROM people WHERE id IN @ids ORDER BY id", new { ids = new List<long> { 1, 3, 99 } }));
                Assert.Empty(m.Query<long>("SELECT id FROM people WHERE id IN @ids", new { ids = new int[0] }));
                Assert.Equal(2L, m.ExecuteScalar<long>("SELECT COUNT(*) FROM people WHERE age > @a AND age + 0 > @a", new { a = 20 }));

                // 첫 줄 / 한 줄
                Assert.Null(m.QueryFirst<Person>("SELECT * FROM people WHERE id = @id", new { id = 99 }));
                Assert.Equal(0, m.QueryFirstOrDefault<int>("SELECT age FROM people WHERE id = 99"));
                Assert.Null(m.QuerySingleOrDefault<Person>("SELECT * FROM people WHERE id = 99"));
                Assert.Throws<InvalidOperationException>(() => m.QuerySingle<Person>("SELECT * FROM people WHERE id = 99"));
                Assert.Throws<InvalidOperationException>(() => m.QuerySingle<Person>("SELECT * FROM people"));

                // 읽는 대로 하나씩 — 중간에 나가도 결과가 닫혀서 다음 질의가 됨
                Assert.Equal("kim", m.QueryLazy<Person>("SELECT * FROM people ORDER BY id").First().UserName);
                Assert.Equal(3, m.QueryLazy<long>("SELECT id FROM people").Count());

                // 비동기, 트랜잭션 안에서도 그대로
                using (var tx = m.BeginTransaction())
                {
                    Assert.Equal(1, await m.ExecuteNonQueryAsync("UPDATE people SET age = @age WHERE id = @id", new { id = 1, age = 31 }));
                    Assert.Equal(31, (await m.QueryFirstAsync<Person>("SELECT * FROM people WHERE id = @id", new { id = 1 })).Age);
                }
                Assert.Equal(30, await m.ExecuteScalarAsync<int>("SELECT age FROM people WHERE id = @id", new { id = 1 })); // 되돌려짐
                Assert.Equal(3, (await m.QueryAsync<Person>("SELECT * FROM people")).Count);

                // 옛 방식 (DBParam) 과 섞어 써도 됨
                Assert.Equal("kim", m.ExecuteScalar("SELECT user_name FROM people WHERE id = @id", new DBParamSQL("@id", 1)));
                Assert.Equal("kim", m.ExecuteScalar<string>("SELECT user_name FROM people WHERE id = @id", (object)new DBParam[] { new DBParamSQL("@id", 1) }));
                Assert.Equal(3L, m.ExecuteScalar<long>("SELECT COUNT(*) FROM people"));

                // 형식이 안 맞으면 어느 열인지 알려 줌
                var bad = Assert.Throws<InvalidCastException>(() => m.Query<Person>("SELECT user_name AS age FROM people"));
                Assert.Contains("age", bad.Message);
                Assert.Throws<ArgumentException>(() => m.Query<int>("SELECT 1", "값 하나"));
            }
        }

        public class Order
        {
            public long Id { get; set; }
            [HS.Database.Extension.Attributes.SQLColumn("order_title")]
            public string Title { get; set; }             // 열 이름을 특성으로
            public long PersonId { get; set; }
            public Person Owner { get; set; }
            public Tag Tag { get; set; }
        }
        public class Tag { public string Code { get; set; } public string Label { get; set; } }

        [Fact]
        public async Task 여러_묶음_여러_객체_여러_건()
        {
            using (var m = await OpenAsync())
            {
                Fill(m);
                m.ExecuteNonQuery("CREATE TABLE orders (id INTEGER PRIMARY KEY, order_title TEXT, person_id INTEGER, tag_code TEXT)");
                m.ExecuteNonQuery("CREATE TABLE tags (code TEXT PRIMARY KEY, label TEXT)");

                // 여러 건 실행 (트랜잭션 안에서)
                using (var tx = m.BeginTransaction())
                {
                    Assert.Equal(3, m.ExecuteMany("INSERT INTO orders (order_title, person_id, tag_code) VALUES (@title, @person, @tag)", new object[]
                    {
                        new { title = "첫 주문", person = 1, tag = "A" },
                        new { title = "둘째", person = 1, tag = (string)null },
                        new Dictionary<string, object> { { "title", "주인 없음" }, { "person", 99 }, { "tag", "B" } },
                    }));
                    Assert.Equal(2, await m.ExecuteManyAsync("INSERT INTO tags (code, label) VALUES (@code, @label)", new List<Tag> { new Tag { Code = "A", Label = "급함" }, new Tag { Code = "B", Label = "보통" } }));
                    tx.Commit();
                }

                // 특성으로 적은 열 이름
                var orders = m.Query<Order>("SELECT * FROM orders ORDER BY id");
                Assert.Equal(new[] { "첫 주문", "둘째", "주인 없음" }, orders.Select(o => o.Title).ToArray());
                Assert.Equal(1, orders[0].PersonId);

                // 여러 결과 묶음
                using (var multi = m.QueryMultiple("SELECT * FROM people WHERE id = @id; SELECT * FROM orders WHERE person_id = @id ORDER BY id; SELECT COUNT(*) FROM tags", new { id = 1 }))
                {
                    Assert.Equal("kim", multi.ReadFirst<Person>().UserName);
                    Assert.Equal(2, multi.Read<Order>().Count);
                    Assert.False(multi.IsConsumed);
                    Assert.Equal(2L, multi.ReadSingle<long>());
                    Assert.Throws<InvalidOperationException>(() => multi.Read<int>()); // 더 없음
                    Assert.True(multi.IsConsumed);
                }
                using (var multi = await m.QueryMultipleAsync("SELECT id FROM people ORDER BY id; SELECT code FROM tags ORDER BY code"))
                {
                    Assert.Equal(new long[] { 1, 2, 3 }, multi.Read<long>());
                    Assert.Equal(new[] { "A", "B" }, multi.Read<string>());
                }
                Assert.Equal(3L, m.ExecuteScalar<long>("SELECT COUNT(*) FROM people")); // 닫힌 뒤 다음 질의

                // 한 줄을 두 객체로 (LEFT JOIN 의 짝 없는 쪽은 null)
                var joined = m.Query<Order, Person, Order>(
                    "SELECT o.id, o.order_title, o.person_id, p.id, p.user_name, p.age FROM orders o LEFT JOIN people p ON p.id = o.person_id WHERE o.id <= @max ORDER BY o.id",
                    (o, p) => { o.Owner = p; return o; }, new { max = 3 });
                Assert.Equal(3, joined.Count);
                Assert.Equal("kim", joined[0].Owner.UserName);
                Assert.Equal(30, joined[0].Owner.Age);
                Assert.Equal(1, joined[0].Id);
                Assert.Null(joined[2].Owner);
                Assert.Equal("주인 없음", joined[2].Title);

                // 세 객체로, 나눌 열 이름이 서로 다름
                var three = m.Query<Order, Person, Tag, Order>(
                    "SELECT o.id, o.order_title, p.id, p.user_name, t.code, t.label FROM orders o LEFT JOIN people p ON p.id = o.person_id LEFT JOIN tags t ON t.code = o.tag_code ORDER BY o.id",
                    (o, p, t) => { o.Owner = p; o.Tag = t; return o; }, null, "id, code");
                Assert.Equal("급함", three[0].Tag.Label);
                Assert.Equal("kim", three[0].Owner.UserName);
                Assert.Null(three[1].Tag);
                Assert.Equal("kim", three[1].Owner.UserName);
                Assert.Null(three[2].Owner);
                Assert.Equal("보통", three[2].Tag.Label);

                // 값 하나짜리 형식과 섞기, 나눌 열이 없으면 알려 줌
                var counts = m.Query<string, long, string>("SELECT p.user_name, COUNT(o.id) AS n FROM people p LEFT JOIN orders o ON o.person_id = p.id GROUP BY p.user_name ORDER BY p.user_name", (name, n) => name + "=" + n, null, "n");
                Assert.Equal(new[] { "O'Brien 한글=0", "kim=2", "lee=0" }, counts.OrderBy(x => x, StringComparer.Ordinal).ToArray());
                Assert.Throws<ArgumentException>(() => m.Query<Order, Person, Order>("SELECT o.id, o.order_title FROM orders o", (o, p) => o, null, "none"));
            }
        }

        [Fact]
        public async Task ADO_NET_과_같은_이름으로_읽기()
        {
            using (var m = await OpenAsync())
            {
                Fill(m);
                using (var r = m.ExecuteReader("SELECT id, user_name, age, score, data, kind FROM people WHERE id = @id", new { id = 1 }))
                {
                    Assert.True(r.Read());
                    Assert.Equal(6, r.FieldCount);
                    Assert.Equal("user_name", r.GetName(1));
                    Assert.Equal(2, r.GetOrdinal("AGE"));
                    Assert.Throws<IndexOutOfRangeException>(() => r.GetOrdinal("none"));
                    Assert.Equal(1, r.GetInt32(0));
                    Assert.Equal(1L, r.GetInt64(0));
                    Assert.Equal("kim", r.GetString(1));
                    Assert.Equal(30m, r.GetDecimal(2));
                    Assert.Equal(1.5, r.GetDouble(3));
                    Assert.Equal(new byte[] { 1, 2, 3 }, r.GetBytes(4));
                    Assert.True(r.GetBoolean(5));
                    Assert.False(r.IsDBNull(3));
                    Assert.Equal("kim", r.GetValue(1));
                    Assert.False(r.Read());
                }
            }
        }

        [Fact]
        public void SQL_의_매개변수_자리_바꾸기()
        {
            var oracle = DBProvider.Get("Oracle").Dialect;   // 접두어 ':'
            var mssql = DBProvider.Get("MSSQL").Dialect;     // 접두어 '@'

            var b = DBBinder.Bind(oracle, "SELECT * FROM t WHERE a = @a AND b IN @list AND c = :a", new { a = 1, list = new[] { "x", "y" }, none = 0 });
            Assert.Equal("SELECT * FROM t WHERE a = :a AND b IN (:list0, :list1) AND c = :a", b.SQL);
            Assert.Equal(new[] { ":a", ":list0", ":list1" }, b.Params.Select(p => p.Key).ToArray());
            Assert.Equal(new object[] { 1, "x", "y" }, b.Params.Select(p => p.Value).ToArray());

            b = DBBinder.Bind(mssql, "SELECT :a, @A", new { a = Kind.Guest });
            Assert.Equal("SELECT @a, @a", b.SQL); // 같은 이름은 (대소문자가 달라도) 매개변수 하나
            Assert.Single(b.Params);
            Assert.Equal(2, b.Params[0].Value); // enum 은 수로

            // 건드리지 않는 것: 글자 값, 따옴표 이름, 주석, @@변수, ::형식, 모르는 이름, 이름에 붙은 @
            string sql = "SELECT '@a ''x'' :a', \"@a\", [@a], `:a`, @@ROWCOUNT, x::int, @other, mail@a -- @a\n/* :a */ FROM t WHERE k = @a";
            b = DBBinder.Bind(oracle, sql, new { a = 1 });
            Assert.Equal(sql.Substring(0, sql.Length - 2) + ":a", b.SQL);
            Assert.Single(b.Params);

            // 매개변수가 없거나 DBParam 이면 SQL 그대로
            Assert.Same(sql, DBBinder.Bind(oracle, sql, null).SQL);
            Assert.Null(DBBinder.Bind(oracle, sql, null).Params);
            var one = new DBParamSQL(":a", 1);
            b = DBBinder.Bind(oracle, sql, one);
            Assert.Same(sql, b.SQL);
            Assert.Same(one, b.Params[0]);
            Assert.Null(DBBinder.Bind(oracle, "SELECT 1 FROM DUAL", new { a = 1 }).Params); // SQL 에 안 나오면 안 보냄

            // 형식 있는 NULL
            b = DBBinder.Bind(oracle, "UPDATE t SET d = @d", new { d = new DBParamSQL(null, null, DbType.Binary) });
            var typed = Assert.IsType<DBParamSQL>(b.Params[0]);
            Assert.Equal(":d", typed.Key);
            Assert.Equal(DbType.Binary, typed.Type);
        }

        [Fact]
        public void 값_바꾸기()
        {
            Assert.Equal(Kind.Guest, HS.Database.Result.DBResult.ConvertTo<Kind>(2m));       // Oracle 의 수 (decimal) → enum
            Assert.Equal(Kind.Staff, HS.Database.Result.DBResult.ConvertTo<Kind>("staff"));
            Assert.Equal(Kind.Guest, HS.Database.Result.DBResult.ConvertTo<Kind?>(2L));
            Assert.Null(HS.Database.Result.DBResult.ConvertTo<Kind?>(DBNull.Value));
            Assert.True(HS.Database.Result.DBResult.ConvertTo<bool>("Y"));
            Assert.False(HS.Database.Result.DBResult.ConvertTo<bool>("N"));
            Assert.True(HS.Database.Result.DBResult.ConvertTo<bool>(1m));
            Assert.Equal(5, HS.Database.Result.DBResult.ConvertTo<int>("5"));
            Assert.Equal(TimeSpan.FromMinutes(90), HS.Database.Result.DBResult.ConvertTo<TimeSpan>("01:30:00"));
            var g = Guid.NewGuid();
            Assert.Equal(g, HS.Database.Result.DBResult.ConvertTo<Guid>(g.ToString()));
            Assert.Equal(g, HS.Database.Result.DBResult.ConvertTo<Guid>(g.ToByteArray()));
            Assert.Equal(g.ToString(), HS.Database.Result.DBResult.ConvertTo<string>(g));
            Assert.Equal(0, HS.Database.Result.DBResult.ConvertTo(null, typeof(int)));
            Assert.Null(HS.Database.Result.DBResult.ConvertTo(null, typeof(int?)));
        }
    }
}
