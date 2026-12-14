namespace mbi.platform.hosting
{
    /// <summary>
    /// The host's SHA-256, given to the platform so that hashing stays in one place (design 3.5.1 and 3.6.6; the add-in's
    /// Conventions Rule 2: SHA-256 only through <c>HashUtility</c>). The host answers with
    /// <c>HashUtility.Sha256Hex(text)</c>.
    /// </summary>
    public interface IContentHasher
    {
        /// <summary>
        /// The SHA-256 of the text's UTF-8 bytes, as 64 lowercase hexadecimal digits. The platform never passes null or
        /// empty text, for which <c>HashUtility</c> answers "".
        /// </summary>
        string Sha256Hex(string text);
    }
}
