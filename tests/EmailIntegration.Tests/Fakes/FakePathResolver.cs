using System.IO;
using mbiXaddin.EmailIntegration.Contracts;

namespace EmailIntegration.Tests.Fakes
{
    public sealed class FakePathResolver : IPathResolver
    {
        private readonly string _root;

        public FakePathResolver(string root)
        {
            _root = root;
            Directory.CreateDirectory(_root);
        }

        public string ResolveDatabasePath(string databaseName)
            => Path.Combine(_root, databaseName);
    }
}
