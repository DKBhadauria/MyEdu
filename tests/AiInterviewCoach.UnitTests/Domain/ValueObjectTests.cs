using AiInterviewCoach.Domain.Common;
using FluentAssertions;
using Xunit;

namespace AiInterviewCoach.UnitTests.Domain;

public class ValueObjectTests
{
    private sealed class Address : ValueObject
    {
        public string City { get; }
        public string ZipCode { get; }

        public Address(string city, string zipCode)
        {
            City = city;
            ZipCode = zipCode;
        }

        protected override IEnumerable<object?> GetEqualityComponents()
        {
            yield return City;
            yield return ZipCode;
        }
    }

    [Fact]
    public void ValueObjects_WithIdenticalValues_ShouldBeEqual()
    {
        var addr1 = new Address("Bengaluru", "560001");
        var addr2 = new Address("Bengaluru", "560001");

        addr1.Should().Be(addr2);
        (addr1 == addr2).Should().BeTrue();
        addr1.GetHashCode().Should().Be(addr2.GetHashCode());
    }

    [Fact]
    public void ValueObjects_WithDifferentValues_ShouldNotBeEqual()
    {
        var addr1 = new Address("Bengaluru", "560001");
        var addr2 = new Address("Mumbai", "400001");

        addr1.Should().NotBe(addr2);
        (addr1 != addr2).Should().BeTrue();
    }
}
