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
            using (var m = DBConnectionSQLite.Connect(":memory:"))
            {
                m.ExecuteNonQuery("CREATE TABLE ext_item (code TEXT PRIMARY KEY, name TEXT, qty INTEGER, at TEXT)");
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
            }
        }
    }
}
