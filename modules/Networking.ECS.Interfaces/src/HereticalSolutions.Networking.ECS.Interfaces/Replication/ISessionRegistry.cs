namespace HereticalSolutions.Networking.ECS.Replication
{
    /// <summary>
    /// Server-side registry of active sessions.
    /// </summary>
    public interface ISessionRegistry
    {
        /// <summary>Create and register a session for a connection. Returns null when full.</summary>
        Session CreateSession(int connectionId, string username);

        bool TryGet(int sessionId, out Session session);
        bool TryGetByConnection(int connectionId, out Session session);
        bool Remove(int sessionId);

        /// <summary>All live sessions. Allocation-free enumeration not guaranteed.</summary>
        System.Collections.Generic.IEnumerable<Session> All { get; }

        int Count { get; }
    }
}
