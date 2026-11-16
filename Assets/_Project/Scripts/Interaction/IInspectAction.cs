namespace AlmostOriginal.Interaction
{
    /// <summary>
    /// İnceleme ekranında (Q) [F] ile yapılan eşyaya özel eylem (ör. dizüstünün ekranını açıp kapatmak).
    /// </summary>
    public interface IInspectAction
    {
        string InspectPrompt { get; }
        void InspectAction();
    }
}
