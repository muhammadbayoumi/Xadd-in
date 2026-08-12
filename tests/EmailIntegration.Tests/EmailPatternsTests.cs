using mbiXaddin.EmailIntegration.Models;
using Xunit;

namespace EmailIntegration.Tests
{
    public class EmailPatternsTests
    {
        [Theory]
        [InlineData("user@example.com", true)]
        [InlineData("first.last@company.co.uk", true)]
        [InlineData("no-email-here", false)]
        [InlineData("@nodomain.com", false)]
        [InlineData("test.user@sub.domain.org", true)]
        public void EmailRegex_DetectsValidEmails(string input, bool expected)
        {
            var match = EmailPatterns.Email.Match(input);
            Assert.Equal(expected, match.Success);
            if (expected)
                Assert.Equal(input.ToLowerInvariant().Trim(), match.Value);
        }

        [Theory]
        [InlineData("user@gmail.com", true)]
        [InlineData("user@outlook.co.uk", true)]
        [InlineData("user@icloud.com", true)]
        [InlineData("user@contoso.com", false)]
        [InlineData("user@example.org", false)]
        public void IsPublicDomain_ClassifiesCorrectly(string email, bool expected)
        {
            Assert.Equal(expected, EmailPatterns.IsPublicDomain(email));
        }

        [Fact]
        public void IsPublicDomain_HandlesNullAndMalformed()
        {
            Assert.False(EmailPatterns.IsPublicDomain(null));
            Assert.False(EmailPatterns.IsPublicDomain(""));
            Assert.False(EmailPatterns.IsPublicDomain("notanemail"));
            Assert.False(EmailPatterns.IsPublicDomain("@domain.com"));
        }
    }
}
