using Offero.Domain.Common;

namespace Offero.Domain.Tests;

public class EntityTests
{
    private sealed class TestEntity : Entity;

    [Fact]
    public void New_entities_get_unique_version7_ids()
    {
        var a = new TestEntity();
        var b = new TestEntity();

        a.Id.ShouldNotBe(Guid.Empty);
        a.Id.ShouldNotBe(b.Id);
        a.Id.Version.ShouldBe(7);
    }
}
