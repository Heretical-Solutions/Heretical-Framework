namespace HereticalSolutions.Networking.ECS.Handshake
{
    /// <summary>
    /// Application-level disconnect reasons, encoded as the first byte of
    /// LiteNetLib's DisconnectInfo.AdditionalData so clients can show the right UI.
    /// </summary>
    public enum AppDisconnectReason : byte
    {
        None = 0,
        ProtocolMismatch,
        BadCredentials,
        ServerFull,
        Kicked,
        BannedTemporarily,
        BannedPermanently,
        GameOver,
        LobbyClosed,
        InstanceMismatch,
        LegacyClient,
    }
}
