using HS.Database.Manager;
using System.Collections.Generic;
using System.Data;
using System.Data.Common;
#if !NET20
using System.Threading.Tasks;
#endif
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database.Connection
{
    /// <summary>
    /// ADO.NET (<see cref="DbConnection"/>) 드라이버를 쓰는 연결의 공통 부분: 상태 / 열기 / 닫기.
    /// DB 종류별 클래스는 연결 문자열 만들기와 드라이버 연결 만들기만 한다.
    /// </summary>
    public abstract class DBConnectionSQL : DBConnection
    {
        protected DBConnectionSQL(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null) : base(Server, ID, PW, DB, Timeout, Param) { }

        /// <summary>드라이버 연결 (형식을 가리지 않고).</summary>
        public DbConnection DbConnector { get; private set; }
        /// <summary>이 연결의 관리자.</summary>
        protected DBManagerSQL ManagerSQL { get; private set; }
        /// <summary>이 연결의 관리자 (열기 전에도 방언 메서드 — GetQuote / GetDBValue / ApplyLimitBuild — 는 쓸 수 있다).</summary>
        public DBManager Manager { get { return ManagerSQL; } }

        /// <summary>생성자에서 한 번 부른다: 드라이버 연결과 관리자를 묶는다.</summary>
        protected void Attach(DbConnection Connector, DBManagerSQL Manager)
        {
            DbConnector = Connector;
            ManagerSQL = Manager;
            Connector.StateChange += (object sender, StateChangeEventArgs e) => OnDBStatusChanged(this, Status);
        }

        public override DBStatus Status
        {
            get
            {
                switch (DbConnector.State)
                {
                    case ConnectionState.Broken: return DBStatus.Fail;
                    case ConnectionState.Closed: return DBStatus.Closed;
                    case ConnectionState.Connecting: return DBStatus.Opening;
                    default: return DBStatus.Opened;
                }
            }
        }
        public override string ServerVersion => DbConnector.ServerVersion;

        public override DBManager Open()
        {
            DbConnector.Open();
            OnOpened();
            return ManagerSQL;
        }
#if !NET20
        public override Task<DBManager> OpenAsync() => OpenAsync(System.Threading.CancellationToken.None);
        public override async Task<DBManager> OpenAsync(System.Threading.CancellationToken Cancel)
        {
            await DbConnector.OpenAsync(Cancel).ConfigureAwait(false);
            await OnOpenedAsync().ConfigureAwait(false);
            return ManagerSQL;
        }
#endif

        /// <summary>연결을 연 바로 뒤 (세션 설정 등).</summary>
        protected virtual void OnOpened() { }
#if !NET20
        protected virtual Task OnOpenedAsync() { OnOpened(); return Task.CompletedTask; }
#endif

        public virtual void Close() { try { DbConnector?.Close(); } catch { } }
    }
}
