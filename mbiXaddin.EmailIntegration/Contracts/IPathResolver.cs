namespace mbiXaddin.EmailIntegration.Contracts
{
    /// <summary>
    /// Resolves module-specific paths without depending on the host application's path helpers.
    /// </summary>
    public interface IPathResolver
    {
        string ResolveDatabasePath(string databaseName);
    }
}
