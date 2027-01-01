namespace SampSharp.Entities.Extensions.Inspector.Tests;

public class InspectorApiTests
{
    private readonly IEntityManager _manager = Fakes.CreateEntityManager();
    private readonly InspectorApi _api;
    private readonly Wallet _wallet;
    private readonly int _handle;

    public InspectorApiTests()
    {
        _api = Fakes.CreateApi(_manager, new InspectorOptions());
        _wallet = _manager.AddComponent<Wallet>(EntityId.NewEntityId());
        _handle = _api.Entities.ReadChildren(null)!.Items[0].Handle;
    }

    [Fact]
    public void SetValue_should_change_a_property()
    {
        Set("Money", "12").ShouldBeTrue();
        Set("Payday", "monday").ShouldBeTrue();

        _wallet.Money.ShouldBe(12);
        _wallet.Payday.ShouldBe(DayOfWeek.Monday);
    }

    [Theory]
    [InlineData("Frozen")]
    [InlineData("_secret")]
    [InlineData("Entity")]
    public void SetValue_should_refuse_what_cannot_be_set(string member)
    {
        Should.Throw<InvalidOperationException>(() => Set(member, "x"));
    }

    [Fact]
    public void Destroy_should_destroy_the_entity()
    {
        _api.Destroy(_handle).ShouldBeTrue();

        _wallet.IsComponentAlive.ShouldBeFalse();
        _api.Destroy(_handle).ShouldBeFalse();
    }

    [Fact]
    public void ReadOverview_should_count_entities_and_components()
    {
        var overview = _api.ReadOverview();

        overview.Entities.ShouldBe(1);
        overview.TopComponents.ShouldHaveSingleItem().Name.ShouldBe("Wallet");
    }

    private bool Set(string member, string value)
    {
        return _api.SetValue(_handle, new SetValueRequest(typeof(Wallet).FullName!, 0, member, value));
    }
}
