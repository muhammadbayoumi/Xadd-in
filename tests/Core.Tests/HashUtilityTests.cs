using System;
using System.IO;
using System.Text;
using mbiXaddin.Core;
using Xunit;

namespace Core.Tests
{
    /// <summary>
    /// Characterizes HashUtility (assessment finding #21): the SHA-256-to-lowercase-hex used for
    /// downloaded-update integrity, the device fingerprint, the schema fingerprint and sync decision
    /// fingerprints. No absolute hash vector was pinned anywhere, so an algorithm/casing/truncation
    /// regression would survive the whole suite. Also pins the deliberate empty-input asymmetry: the
    /// string and byte[] overloads return "" for empty, while the Stream overload hashes an empty stream.
    /// </summary>
    public class HashUtilityTests
    {
        private const string HelloSha = "2cf24dba5fb0a30e26e83b2ac5b9e29e1b161e5c1fa7425e73043362938b9824";
        private const string EmptySha = "e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855";

        [Fact]
        public void Sha256Hex_KnownVector()
            => Assert.Equal(HelloSha, HashUtility.Sha256Hex("hello"));

        [Fact]
        public void Sha256Hex_Is64CharLowercaseHex()
            => Assert.Matches("^[0-9a-f]{64}$", HashUtility.Sha256Hex("anything"));

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public void Sha256Hex_NullOrEmptyString_ReturnsEmpty_NotHashOfEmpty(string input)
            => Assert.Equal(string.Empty, HashUtility.Sha256Hex(input));

        [Fact]
        public void Sha256Hex_StringOverload_EqualsByteOverloadOverUtf8()
            => Assert.Equal(HashUtility.Sha256Hex("hello"),
                            HashUtility.Sha256Hex(Encoding.UTF8.GetBytes("hello")));

        [Fact]
        public void Sha256Hex_NullOrEmptyBytes_ReturnsEmpty()
        {
            Assert.Equal(string.Empty, HashUtility.Sha256Hex((byte[])null));
            Assert.Equal(string.Empty, HashUtility.Sha256Hex(Array.Empty<byte>()));
        }

        [Fact]
        public void Sha256Hex_IsCaseSensitiveOnInput()
            => Assert.NotEqual(HashUtility.Sha256Hex("hello"), HashUtility.Sha256Hex("Hello"));

        [Fact]
        public void Sha256Hex_NullStream_ReturnsEmpty()
            => Assert.Equal(string.Empty, HashUtility.Sha256Hex((Stream)null));

        [Fact]
        public void Sha256Hex_EmptyStream_HashesEmpty_NotEmptyString()
        {
            // Deliberate asymmetry: unlike the string/byte[] overloads, the Stream overload has no empty
            // guard, so an empty stream yields the SHA-256 of zero bytes.
            using (var ms = new MemoryStream())
                Assert.Equal(EmptySha, HashUtility.Sha256Hex(ms));
        }

        [Fact]
        public void Sha256Hex_StreamOverText_MatchesStringOverload()
        {
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes("hello")))
                Assert.Equal(HelloSha, HashUtility.Sha256Hex(ms));
        }
    }
}
