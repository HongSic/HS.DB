# HS.Database
DB to HS Library by @HSKernel

`v2` 브랜치: 이름이 HS.DB 에서 HS.Database 로 바뀌었고 v1 (`main`) 과 호환되지 않습니다.

## 구성
| DLL | 내용 | 대상 |
|---|---|---|
| HS.Database | 공통 (드라이버 참조 없음) | netstandard2.1, net20 |
| HS.Database.MSSQL | SQL Server (Microsoft.Data.SqlClient, net20 은 System.Data.SqlClient) | netstandard2.1, net20 |
| HS.Database.MySQL | MySQL / MariaDB (MySql.Data) | netstandard2.1 |
| HS.Database.MySqlConnector | MySQL / MariaDB (MySqlConnector) — 위와 둘 중 하나만 참조 | netstandard2.1 |
| HS.Database.PostgreSQL | PostgreSQL (Npgsql) | netstandard2.1 |
| HS.Database.Oracle | Oracle (Oracle.ManagedDataAccess.Core) | netstandard2.1 |
| HS.Database.SQLite | SQLite (Microsoft.Data.Sqlite) | netstandard2.1 |

## 쓰기
```csharp
// 접속 정보는 공장 하나에. 여러 스레드가 같이 써도 된다
var factory = DBFactory.Create("MSSQL", "서버", "아이디", "비밀번호", "DB");

using (DBManager db = factory.Open())            // 작업마다 연다 (연결 풀이 다시 쓴다)
using (DBTransaction tx = db.BeginTransaction()) // Commit 없이 닫히면 되돌린다
{
    object id = db.ExecuteInsert("INSERT INTO T (NAME) VALUES (@name)", new DBParamSQL("@name", "값"));

    using (DBResult rows = db.Execute("SELECT ID, NAME FROM T WHERE ID > @id", new DBParamSQL("@id", 0)))
        foreach (var row in rows) Console.WriteLine(row.Get<int>("ID") + " " + row.Get<string>("NAME"));

    List<string> names = db.Query("SELECT NAME FROM T", row => row.Get<string>(0));
    tx.Commit();
}
```
- 방언 (따옴표, 쪽 나누기, 값 → SQL): `factory.Dialect` / `db.Dialect` (`DBDialect`)
- 명령 시간 제한: `factory.CommandTimeout`, `db.CommandTimeout`. 취소: `CancellationToken` 을 받는 `...Async`
- 특성으로 표 다루기: `HS.Database.Extension` (`[SQLTable]`, `[SQLColumn]`, `db.SQLInsert(obj)`, `db.SQLQuery<T>()`)

## 객체로 주고 객체로 받기
Dapper 처럼 매개변수를 객체로 주고 결과를 객체로 받습니다. 기존 `Execute` / `ExecuteNonQuery` / `ExecuteOnce` 를 거치므로 트랜잭션, 시간 제한, DB 별 우회가 그대로 적용됩니다.
```csharp
List<User> users = db.Query<User>("SELECT id, user_name, age FROM users WHERE age >= @age AND kind IN @kinds",
                                  new { age = 20, kinds = new[] { 1, 2 } });
User one   = db.QueryFirst<User>("SELECT * FROM users WHERE id = @id", new { id = 7 });   // 없으면 null
long count = db.ExecuteScalar<long>("SELECT COUNT(*) FROM users");
int rows   = db.ExecuteNonQuery("UPDATE users SET age = @age WHERE id = @id", new { id = 7, age = 31 });
foreach (User u in db.QueryLazy<User>("SELECT * FROM big_table")) { }                      // 모으지 않고 하나씩
```
- 매개변수 (`DBBinder`): 익명 형식 / 객체 / `IDictionary` / `DBParam`. SQL 의 `@이름` 과 `:이름` 을 그 DB 의 접두어로 바꾸므로 한 SQL 을 여러 DB 에 씁니다. 목록은 `(@이름0, @이름1 …)` 로 펼치고 빈 목록은 `(NULL)` 이 됩니다. SQL 에 없는 속성은 보내지 않습니다. 형식이 필요한 NULL 은 값 자리에 `new DBParamSQL(null, null, DbType.Binary)` 를 넣습니다.
- 결과 (`DBMap`): 열 이름과 같은 속성 · 필드에 넣습니다. 대소문자와 밑줄은 무시합니다 (`user_name` → `UserName`). 수 / 글자 / 날짜 같은 형식은 첫 칸, `Dictionary<string, object>` 는 열 이름 → 값입니다. 매개변수 없는 생성자가 없으면 생성자 인수 이름으로 맞춥니다.
- `QueryFirst` 는 줄이 없으면 기본값을 돌려줍니다 (Dapper 의 `QueryFirstOrDefault`). 꼭 한 줄이어야 하면 `QuerySingle` 을 씁니다.
- ADO.NET 과 같은 이름: `ExecuteScalar` (= `ExecuteOnce`), `ExecuteReader` (= `Execute`), 결과의 `GetInt32` / `GetString` / `GetOrdinal` / `FieldCount` / `IsDBNull` 등.
- 여러 결과 묶음: `using (var multi = db.QueryMultiple("SELECT …; SELECT …", param)) { multi.ReadFirst<User>(); multi.Read<Order>(); }`. Oracle 은 명령 하나에 SELECT 를 여럿 넣을 수 없습니다.
- 한 줄을 여러 객체로 (JOIN): `db.Query<Order, User, Order>(sql, (o, u) => { o.User = u; return o; }, param, "id")`. 끝의 값은 다음 객체가 시작하는 열 이름이고, 그 구간이 모두 NULL 이면 그 객체는 null 입니다 (LEFT JOIN). 세 객체까지 됩니다.
- 여러 건 실행: `db.ExecuteMany("INSERT … VALUES (@a, @b)", 목록)`. 항목마다 한 번씩 실행하고 줄 수를 더합니다. 트랜잭션은 따로 열지 않습니다.
- 열 이름이 속성 이름과 다르면 `[SQLColumn("열 이름")]` 을 붙입니다.
- 없는 것: 저장 프로시저의 출력값을 객체로 받기. 출력값은 `DBParamSQL` 의 `Direction` 과 `OutputValue` 를 씁니다.

## 시험
`HS.Database.Tests` — SQLite 로 늘 돌고, 다른 DB 는 환경변수 `HSDB_TEST_MSSQL` / `MYSQL` / `POSTGRESQL` / `ORACLE` = `서버;포트;아이디;비밀번호;DB` 가 있을 때만 돕니다 (표 `hsdb_test` 를 만들고 지움). Oracle 은 끝에 `;서비스 이름` 을 더 씁니다.

## Oracle 판
`HS.Database.Oracle` 이 만드는 SQL 은 10g 에서 되는 문법만 씁니다.
- 쪽 나누기: `ROWNUM` (12c 의 `OFFSET … FETCH` 를 쓰지 않음)
- 새 행 번호: `ExecuteInsertKey` (`INSERT … RETURNING 열 INTO`). 번호는 표 쪽에서 채워야 합니다 — 12c 부터는 IDENTITY 열, 그 전에는 시퀀스 + 트리거
- 날짜 / 바이너리 값: `TIMESTAMP '…'`, `HEXTORAW('…')`

드라이버 (Oracle.ManagedDataAccess.Core 23) 의 공식 지원은 19c 부터입니다. 23ai 와 10g XE (10.2.0.1) 에서 시험했습니다.

**10g 의 LOB**: 10g 에서는 드라이버가 BLOB / CLOB 열이 든 줄을 읽지 못합니다 (`TTC Error` — 드라이버 2.19 / 3.21 / 23 모두). 그래서 서버가 10g 이하이면 `DBManagerOracle` 이 저절로 우회합니다.
- 읽기: `Execute` / `ExecuteOnce` / `Query` / `GetJSON` (비동기 포함) 의 SELECT 에 LOB 열이 있으면 `DBMS_LOB.SUBSTR` 조각 질의로 바꿔 실행하고 다시 묶습니다. 값과 순서는 그대로입니다. `LobWorkaround` 로 켜고 끌 수 있습니다 (기본 null = 10g 이하에서만).
- 쓰기: 4000 바이트를 넘는 글자 매개변수는 CLOB 으로 보냅니다 (그냥 보내면 서버가 ORA-00600).
- 제한: 질의를 실행하기 전에 열 정보를 한 번 더 묻고, 큰 LOB 은 조각 수만큼 줄이 늘어 느립니다. 열 이름이 겹치는 질의와 `FOR UPDATE` 는 안 됩니다. CLOB 안의 보충 문자 (이모지 등) 가 1000 글자 경계에 걸치면 `NotSupportedException` 이 납니다. `CreateCommand` 로 직접 만든 명령에는 적용되지 않습니다.

그 밖의 것 (글자 / 수 / 날짜 열, 매개변수, 트랜잭션, `RETURNING INTO`, 쪽 나누기, Extension) 은 10g 에서 그대로 됩니다.
