namespace Tests.Shared
{
    /// <summary>
    /// What the source guards need to know of how C# spells a method's head. Two guards read it: the module code rules
    /// G13 (Sync.Tests), for an async void, and the async-without-await guard (Core.Tests), for any async method.
    /// </summary>
    internal static class CSharpSource
    {
        /// <summary>
        /// The modifiers that can stand between async and a method's return type, as a regex. C# takes a method's
        /// modifiers in any order, so "async static void" is as much an async void as "static async void".
        /// </summary>
        public const string ModifiersAfterAsync =
            @"(?:(?:static|public|private|protected|internal|override|virtual|sealed|new|unsafe|extern|partial|readonly)\s+)*";
    }
}
