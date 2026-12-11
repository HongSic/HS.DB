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

## 시험
`HS.Database.Tests` — SQLite 로 늘 돌고, 다른 DB 는 환경변수 `HSDB_TEST_MSSQL` / `MYSQL` / `POSTGRESQL` / `ORACLE` = `서버;포트;아이디;비밀번호;DB` 가 있을 때만 돕니다 (표 `hsdb_test` 를 만들고 지움). Oracle 은 끝에 `;서비스 이름` 을 더 씁니다.

## Oracle 판
`HS.Database.Oracle` 이 만드는 SQL 은 10g 에서 되는 문법만 씁니다.
- 쪽 나누기: `ROWNUM` (12c 의 `OFFSET … FETCH` 를 쓰지 않음)
- 새 행 번호: `ExecuteInsertKey` (`INSERT … RETURNING 열 INTO`). 번호는 표 쪽에서 채워야 합니다 — 12c 부터는 IDENTITY 열, 그 전에는 시퀀스 + 트리거
- 날짜 / 바이너리 값: `TIMESTAMP '…'`, `HEXTORAW('…')`

드라이버 (Oracle.ManagedDataAccess.Core 23) 의 공식 지원은 19c 부터입니다. 23ai 와 10g XE (10.2.0.1) 에서 시험했습니다.

**10g 에서 안 되는 것**: BLOB / CLOB 열을 SELECT 로 읽으면 드라이버가 `TTC Error` 를 냅니다 (드라이버 2.19 / 3.21 / 23 모두, 유니켐의 10.2.0.3 / 10.2.0.5 에서도 같음). 넣기는 됩니다. 읽을 때는 `DBMS_LOB.SUBSTR(열, 2000, 위치)` 로 나눠 읽거나 PL/SQL 출력 매개변수 (`BEGIN SELECT 열 INTO :o FROM … ; END;`) 로 받습니다. 그 밖의 것 (글자 / 수 / 날짜 열, 매개변수, 트랜잭션, `RETURNING INTO`, 쪽 나누기, Extension) 은 10g 에서 됩니다.
