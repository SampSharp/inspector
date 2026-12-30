using System.Numerics;
using SampSharp.Entities;
using SampSharp.Entities.SAMP;

namespace TestMode.Inspector;

public class Ownership : Component
{
    private int _visits;

    public string Owner { get; set; } = "Alice";
    public List<string> Keys { get; } = ["front", "back"];
    public DayOfWeek Payday { get; set; } = DayOfWeek.Friday;
    public int Visits => _visits;

    public void Visit() => _visits++;
}

public class Garage : Component
{
    public int Capacity { get; set; } = 4;
}

public class WorldSystem(IEntityManager entityManager, IEventDispatcher events) : ISystem
{
    private Ownership? _ownership;

    [Event]
    public void OnGameModeInit(IWorldService world)
    {
        var infernus = world.CreateVehicle(VehicleModelType.Infernus, new Vector3(0, 0, 3), 0, 1, 1);
        _ownership = infernus.AddComponent<Ownership>();
        world.CreateVehicle(VehicleModelType.Sultan, new Vector3(5, 0, 3), 90, 3, 3);
        world.CreateActor(61, new Vector3(2, 2, 3), 180);
        world.CreateTextLabel("<img src=x onerror=alert(1)>", Color.White, new Vector3(0, 0, 4), 50);

        // A tree of plain entities, with more children than one page of the tree holds.
        var yard = EntityId.NewEntityId();
        entityManager.AddComponent<Garage>(yard);

        for (var i = 0; i < 250; i++)
        {
            entityManager.AddComponent<Garage>(EntityId.NewEntityId(), yard);
        }
    }

    // Keeps values changing and events coming, to see the page follow them.
    [Timer(2000)]
    public void Visit()
    {
        if (_ownership is { IsComponentAlive: true })
        {
            _ownership.Visit();
            events.Invoke("OnOwnershipVisit", _ownership.Entity, _ownership.Visits);
        }
    }

    [Event]
    public void OnOwnershipVisit(Ownership ownership, int visits)
    {
    }

    [Event]
    public void OnPlayerConnect(Player player)
    {
        player.AddComponent<Garage>();
        player.SendClientMessage("The inspector is on http://localhost:5075/");
    }
}
