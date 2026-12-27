namespace Client.Domain.Services
{
    /// <summary>Base contract shared by backend tool services.</summary>
    public interface ITool
    {
        string Name { get; }
    }
}
