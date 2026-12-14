namespace mbi.platform.modules
{
    /// <summary>
    /// The version of the contract between the host and its modules (design 2.2.2). A module states the version it was
    /// built against in its <see cref="ModuleIdentity"/>, and the runtime refuses it unless <see cref="IsCompatible"/>
    /// holds (guard G10).
    /// </summary>
    public static class ModuleContract
    {
        /// <summary>The contract's major version. A module built for another major is refused.</summary>
        public const int Major = 1;

        /// <summary>
        /// The contract's minor version. A module built for a newer minor may call a service this host does not have, so
        /// it is refused.
        /// </summary>
        public const int Minor = 0;

        /// <summary>
        /// Whether a module built against contract <paramref name="moduleMajor"/>.<paramref name="moduleMinor"/> can run in
        /// this host: the same major, and a minor no newer than this host's (design 2.2.6; MS 5.6).
        /// </summary>
        public static bool IsCompatible(int moduleMajor, int moduleMinor)
            => moduleMajor == Major && moduleMinor <= Minor;
    }
}
