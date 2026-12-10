using System;
using System.Data.Common;

namespace HS.Database
{
    /// <summary>
    /// 열려 있는 트랜잭션. <see cref="Commit"/> 을 부르지 않고 닫히면 (예외 포함) 되돌린다.
    /// <code>using (var tx = manager.BeginTransaction()) { ...; tx.Commit(); }</code>
    /// </summary>
    public sealed class DBTransaction : IDisposable
    {
        readonly Action<DBTransaction> closed;
        internal DBTransaction(DbTransaction Transaction, Action<DBTransaction> Closed) { DbTransaction = Transaction; closed = Closed; }

        /// <summary>드라이버 트랜잭션.</summary>
        public DbTransaction DbTransaction { get; private set; }
        /// <summary>확정했거나 되돌려서 끝났는지.</summary>
        public bool IsCompleted { get; private set; }

        public void Commit() { End(true); }
        public void Rollback() { End(false); }

        void End(bool Commit)
        {
            if (IsCompleted) throw new InvalidOperationException("이미 끝난 트랜잭션입니다");
            IsCompleted = true;
            try { if (Commit) DbTransaction.Commit(); else DbTransaction.Rollback(); }
            finally { closed(this); DbTransaction.Dispose(); }
        }

        public void Dispose()
        {
            if (IsCompleted) return;
            try { End(false); } catch { /* 연결이 이미 끊긴 경우 등 */ }
        }
    }
}
