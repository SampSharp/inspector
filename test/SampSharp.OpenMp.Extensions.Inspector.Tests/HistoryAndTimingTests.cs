namespace SampSharp.Entities.Extensions.Inspector.Tests;

public class HistoryAndTimingTests
{
    private readonly IEntityManager _manager = Fakes.CreateEntityManager();

    [Fact]
    public void Timeline_should_list_the_components_which_came_and_went()
    {
        var history = new EntityHistory(_manager);
        history.Attach(Fakes.CreateEventDispatcher(_manager, new object()));
        var entity = EntityId.NewEntityId();
        _manager.AddComponent<Wallet>(entity);
        var second = _manager.AddComponent<Wallet>(entity);

        _manager.Destroy(second);

        history.Read(entity).Select(x => (x.Component, x.Added))
            .ShouldBe([("Wallet", true), ("Wallet", true), ("Wallet", false)]);
    }

    [Fact]
    public void Timeline_should_keep_the_last_changes()
    {
        var history = new EntityHistory(_manager);
        history.Attach(Fakes.CreateEventDispatcher(_manager, new object()));
        var entity = EntityId.NewEntityId();

        for (var i = 0; i < EntityHistory.Capacity + 5; i++)
        {
            _manager.AddComponent<Wallet>(entity);
        }

        history.Read(entity).Length.ShouldBe(EntityHistory.Capacity);
    }

    [Fact]
    public void Timings_should_add_up_the_handlers_of_an_event()
    {
        var system = new SlowSystem();
        var dispatcher = Fakes.CreateEventDispatcher(_manager, system);
        var timings = new EventTimings();
        timings.Attach(dispatcher, ["OnSlow", "OnSlow"]);

        dispatcher.Invoke("OnSlow");
        dispatcher.Invoke("OnSlow");

        var timing = timings.Read().ShouldHaveSingleItem();
        timing.Count.ShouldBe(2);
        timing.LongestMilliseconds.ShouldBeGreaterThanOrEqualTo(4);
        timing.TotalMilliseconds.ShouldBeGreaterThanOrEqualTo(8);
        system.Calls.ShouldBe(2);
    }

    private sealed class SlowSystem : ISystem
    {
        public int Calls { get; private set; }

        [Event]
        public void OnSlow()
        {
            Calls++;
            Thread.Sleep(5);
        }
    }
}
