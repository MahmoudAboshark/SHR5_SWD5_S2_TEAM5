using TaskFlow.Infrastructure;
using Xunit;

namespace TaskFlow.Tests
{
    public class EmailDomainTests
    {
        [Theory]
        [InlineData("user@gmail.com")]
        [InlineData("User.Name@YAHOO.com")]
        [InlineData("a@outlook.com")]
        [InlineData("a@iCloud.com")]
        [InlineData("  user@gmail.com  ")]
        public void AllowedDomains_AreAccepted(string email)
        {
            Assert.True(AllowedEmailDomainsAttribute.IsAllowed(email));
        }

        [Theory]
        [InlineData("user@")]
        [InlineData("user@g")]
        [InlineData("user@gmail")]
        [InlineData("user@gmail.co")]
        [InlineData("user@evilgmail.com")]
        [InlineData("user@mail.gmail.com")]
        [InlineData("user@hotmail.com")]
        [InlineData("@gmail.com")]
        [InlineData("a b@gmail.com")]
        [InlineData("a@@gmail.com")]
        [InlineData("plainaddress")]
        public void OtherAddresses_AreRejected(string email)
        {
            Assert.False(AllowedEmailDomainsAttribute.IsAllowed(email));
        }

        [Fact]
        public void EmptyValue_IsLeftToRequiredAttribute()
        {
            var attribute = new AllowedEmailDomainsAttribute();

            Assert.True(attribute.IsValid(null));
            Assert.True(attribute.IsValid(""));
        }
    }
}