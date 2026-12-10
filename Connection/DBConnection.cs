using System.Collections.Generic;
#if !NET20
using System.Threading.Tasks;
#endif
#if NET20
using DBParamMap = System.Collections.Generic.IDictionary<string, string>;
#else
using DBParamMap = System.Collections.Generic.IReadOnlyDictionary<string, string>;
#endif

namespace HS.Database
{
    public delegate void DBStatusChangedEventHandler(object sender, DBStatus Status);
    public abstract class DBConnection
    {
        public DBConnection(string Server, string ID, string PW, string DB, int Timeout, DBParamMap Param = null)
        {
            this.Timeout = Timeout;
            this.Server = Server;
            this.ID = ID;
            this.PW = PW;
            this.DB = DB;
            this.Param = Param;
        }

        //DBStatus _Status;
        //public virtual DBStatus Status { get { return _Status; } protected set { _Status = value; OnDBStatusChanged(this, value); } }
        public abstract string Kind { get; }

        public abstract DBStatus Status { get; }
        public abstract string ServerVersion { get; }

        public abstract string ConnectionString { get; }

        public virtual string Server { get; private set; }
        public virtual string ID { get; private set; }
        public virtual string PW { get; private set; }
        public virtual string DB { get; private set; }
        
        public virtual int Timeout { get; private set; }

        public virtual DBParamMap Param { get; protected set; }

        public virtual event DBStatusChangedEventHandler StatusChanged;

        public abstract DBManager Open();
#if !NET20
        public abstract Task<DBManager> OpenAsync();
        /// <summary>취소할 수 있게 연다 (기본 구현은 열기 전에만 취소를 본다).</summary>
        public virtual Task<DBManager> OpenAsync(System.Threading.CancellationToken Cancel) { Cancel.ThrowIfCancellationRequested(); return OpenAsync(); }
#endif


        /*
        public abstract DBManager Open();
#if !NET20
        public abstract Task<DBManager> OpenAsync();
#endif
        public abstract void Close();

        public void Reconnect()
        {
            Close();
            Open();
        }
#if !NET20
        public async Task ReconnectAsync()
        {
            Close();
            await OpenAsync();
        }
#endif
        */

        protected virtual void OnDBStatusChanged(object sender, DBStatus Status)
        {
            if (StatusChanged != null) try { StatusChanged.Invoke(this, Status); } catch { }
        }

        protected string GetParam(string Key)
        {
            if(Param != null)
            {
                if (Param.ContainsKey(Key)) return Param[Key];
                else if (Param.ContainsKey(Key.ToLower())) return Param[Key.ToLower()];
                else if (Param.ContainsKey(Key.ToUpper())) return Param[Key.ToUpper()];
            }
            return null;
        }
    }
}
