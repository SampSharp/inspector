namespace SampSharp.Entities.Extensions.Inspector.Tests;

public class EventLogTests
{
    private readonly IEntityManager _manager = Fakes.CreateEntityManager();

    [Fact]
    public void Attach_should_log_events_and_keep_their_result()
    {
        var events = CreateLog(new InspectorOptions());
        var system = new Answering();
        var dispatcher = Fakes.CreateEventDispatcher(_manager, system);
        events.Attach(dispatcher, ["OnQuestion", "OnUnhandled"]);
        var entity = EntityId.NewEntityId();
        _manager.AddComponent<Wallet>(entity);

        dispatcher.InvokeAs("OnQuestion", false, entity).ShouldBeTrue();
        dispatcher.Invoke("OnUnhandled", "text", 3);

        var entries = events.Read(0);
        entries.Select(x => x.Name).ShouldBe(["OnQuestion", "OnUnhandled"]);
        entries[0].Arguments.ShouldHaveSingleItem().Value.ShouldBe("Wallet");
        entries[0].Arguments[0].Link.ShouldNotBeNull();
        entries[1].Arguments.Select(x => x.Value).ShouldBe(["text", "3"]);
    }

    [Fact]
    public void Attach_should_skip_ignored_events()
    {
        var events = CreateLog(new InspectorOptions());
        var dispatcher = Fakes.CreateEventDispatcher(_manager, new Answering());
        events.Attach(dispatcher, ["OnPlayerUpdate"]);

        dispatcher.Invoke("OnPlayerUpdate");

        events.Read(0).ShouldBeEmpty();
    }

    [Fact]
    public void Record_should_keep_the_last_events()
    {
        var events = CreateLog(new InspectorOptions { EventLogCapacity = 2 });

        events.Record("A", []);
        events.Record("B", []);
        events.Record("C", []);

        events.Read(0).Select(x => x.Name).ShouldBe(["B", "C"]);
        events.Read(2).ShouldHaveSingleItem().Name.ShouldBe("C");
    }

    private EventLog CreateLog(InspectorOptions options)
    {
        return new EventLog(new EntityReader(_manager), options);
    }

    private sealed class Answering : ISystem
    {
        [Event]
        public bool OnQuestion(Wallet wallet) => true;
    }
}
