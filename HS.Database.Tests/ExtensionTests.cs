using HS.Database.Connection;
using HS.Database.Extension;
using HS.Database.Extension.Attributes;
using System;
using System.Collections.Generic;
using Xunit;

namespace HS.Database.Tests
{
    [SQLTable("ext_item")]
    public class ExtItem
    {
        [SQLColumn("code", true)] public string Code { get; set; }
        [SQLColumn("name")] public string Name { get; set; }
        [SQLColumn("qty")] public long Qty { get; set; }
        [SQLColumn("at")] public DateTime At { get; set; }
    }

    /// <summary>Extension (특성으로 표를 다루는 부분) 이 SQLite 에서 도는지.</summary>
    public class ExtensionTests
    {
        [Fact]
        public void 넣고_읽고_고치고_지우기()
        {
            using (var m = DBConnectionSQLite.Connect(":memory:")) Run(m, "CREATE TABLE ext_item (code TEXT PRIMARY KEY, name TEXT, qty INTEGER, at TEXT)");
        }

        /// <summary>Oracle 에서도 같은 동작 (10g 에서 되는 형식만 쓴 표).</summary>
        public static void RunOracle(DBManager m) => Run(m, "CREATE TABLE ext_item (code VARCHAR2(20) PRIMARY KEY, name NVARCHAR2(100), qty NUMBER(19), at TIMESTAMP(3))");

        static void Run(DBManager m, string CreateSQL)
        {
            try { m.ExecuteNonQuery("DROP TABLE ext_item"); } catch { }
            m.ExecuteNonQuery(CreateSQL);
            try
            {
                var when = new DateTime(2026, 3, 4, 15, 6, 7);

                Assert.Equal(1, m.SQLInsert(new ExtItem { Code = "A", Name = "O'Brien", Qty = 3, At = when }));
                Assert.Equal(1, m.SQLInsertUnsafe(new ExtItem { Code = "B", Name = "it's 한글", Qty = 5, At = when }));

                List<ExtItem> all = m.SQLQuery<ExtItem>();
                Assert.Equal(2, all.Count);
                var a = all.Find(x => x.Code == "A"); var b = all.Find(x => x.Code == "B");
                Assert.Equal("O'Brien", a.Name); Assert.Equal(3, a.Qty); Assert.Equal(when, a.At);
                Assert.Equal("it's 한글", b.Name); Assert.Equal(5, b.Qty); Assert.Equal(when, b.At);

                a.Name = "새 이름"; a.Qty = 9;
                Assert.Equal(1, m.SQLUpdate(a));
                var again = new ExtItem { Code = "A" };
                Assert.True(m.SQLQueryInstance(again));
                Assert.Equal("새 이름", again.Name); Assert.Equal(9, again.Qty);

                Assert.Equal(1, m.SQLDelete(b));
                Assert.Single(m.SQLQuery<ExtItem>());

                // 쪽 나누기 (Oracle 은 ROWNUM 방식)
                for (int i = 0; i < 5; i++) m.SQLInsert(new ExtItem { Code = "P" + i, Name = "쪽", Qty = i, At = when });
                var page = m.SQLQuery<ExtItem>(null, new[] { new ColumnOrderBy("code") }, 2, 3);
                Assert.Equal(new[] { "P1", "P2", "P3" }, page.ConvertAll(x => x.Code));
            }
            finally { try { m.ExecuteNonQuery("DROP TABLE ext_item"); } catch { } }
        }
    }
}
