namespace SampSharp.Entities.Extensions.Inspector.Tests;

public class ComponentEventTests
{
    private readonly IEntityManager _manager = Fakes.CreateEntityManager();
    private readonly InspectorOptions _options = new() { EventLogCapacity = 2 };
    private readonly IEventDispatcher _dispatcher;
    private readonly EventLog _events;

    public ComponentEventTests()
    {
        _dispatcher = Fakes.CreateEventDispatcher(_manager, new object());
        _events = new EventLog(new EntityReader(_manager), _options);
        _events.Attach(_dispatcher, BuiltInEvents.Names);
    }

    [Fact]
    public void Added_component_should_be_logged_by_its_type_and_entity()
    {
        _manager.AddComponent<Wallet>(EntityId.NewEntityId());

        var entry = _events.Read(0).ShouldHaveSingleItem();

        entry.Name.ShouldBe("OnComponentAdded");
        entry.Arguments[0].Value.ShouldBe("Wallet");
        entry.Arguments[1].Value.ShouldBe("Wallet");
        entry.Arguments[1].Link.ShouldNotBeNull();
    }

    [Fact]
    public void Destroyed_component_should_be_logged()
    {
        var wallet = _manager.AddComponent<Wallet>(EntityId.NewEntityId());

        _manager.Destroy(wallet);

        _events.Read(0).Select(x => x.Name).ShouldBe(["OnComponentAdded", "OnComponentDestroying"]);
        _events.Read(1).ShouldHaveSingleItem().Arguments[0].Value.ShouldBe("Wallet");
    }

    [Fact]
    public void Component_events_should_not_push_other_events_out_of_the_log()
    {
        _events.Record("OnPlayerSpawn", []);

        for (var i = 0; i < 5; i++)
        {
            _manager.AddComponent<Wallet>(EntityId.NewEntityId());
        }

        _events.Read(0).Select(x => x.Sequence).ShouldBe([1, 5, 6]);
    }

    [Fact]
    public void Change_feed_should_count_added_and_destroyed_components()
    {
        var changes = new ChangeFeed();
        changes.Attach(_dispatcher);

        var wallet = _manager.AddComponent<Wallet>(EntityId.NewEntityId());
        _manager.Destroy(wallet);

        changes.Structure.ShouldBe(2);
    }
}
