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

public class Parcel : Component
{
    public string Recipient { get; set; } = "";
    public double Weight { get; set; }
}

public class Alarm : Component
{
    public int Level { get; set; } = 3;
}

public class WorldSystem(IEntityManager entityManager, IEventDispatcher events) : ISystem
{
    private static readonly string[] _recipients = ["Alice", "Bob", "Carol", "Dave"];

    private readonly Queue<Parcel> _parcels = new();
    private Ownership? _ownership;
    private Vehicle? _infernus;
    private Actor? _actor;
    private int _tick;
    private int _delivered;

    [Event]
    public void OnGameModeInit(IWorldService world)
    {
        var infernus = world.CreateVehicle(VehicleModelType.Infernus, new Vector3(0, 0, 3), 0, 1, 1);
        _infernus = infernus;
        _ownership = infernus.AddComponent<Ownership>();
        world.CreateVehicle(VehicleModelType.Sultan, new Vector3(5, 0, 3), 90, 3, 3);
        _actor = world.CreateActor(61, new Vector3(2, 2, 3), 180);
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

    // The actor walks in a circle and the health of the vehicle goes up and down, to watch.
    [Timer(500)]
    public void Move()
    {
        _tick++;

        if (_actor is { IsComponentAlive: true })
        {
            _actor.Position = new Vector3(2 + 3 * MathF.Cos(_tick / 8f), 2 + 3 * MathF.Sin(_tick / 8f), 3);
        }

        if (_infernus is { IsComponentAlive: true })
        {
            _infernus.Health = 650 + 350 * MathF.Sin(_tick / 10f);
        }
    }

    // Parcels arrive and are taken away again, to see entities come and go.
    [Timer(3000)]
    public void Deliver()
    {
        var parcel = entityManager.AddComponent<Parcel>(EntityId.NewEntityId());
        parcel.Recipient = _recipients[_delivered % _recipients.Length];
        parcel.Weight = Math.Round(1 + Random.Shared.NextDouble() * 9, 1);
        _parcels.Enqueue(parcel);
        events.Invoke("OnParcelDelivered", parcel.Entity, parcel.Recipient, ++_delivered);

        if (_parcels.Count > 5)
        {
            entityManager.Destroy(_parcels.Dequeue().Entity);
        }
    }

    // The alarm of the Infernus goes on and off, for the timeline of the vehicle.
    [Timer(7000)]
    public void ToggleAlarm()
    {
        if (_infernus is not { IsComponentAlive: true })
        {
            return;
        }

        if (_infernus.GetComponent<Alarm>() is { } alarm)
        {
            entityManager.Destroy(alarm);
        }
        else
        {
            _infernus.AddComponent<Alarm>();
        }
    }

    // Takes a while now and then, to see it in the timings.
    [Event]
    public void OnParcelDelivered(Parcel parcel, string recipient, int number)
    {
        Thread.Sleep(Random.Shared.Next(1, 8));
    }

    [Event]
    public void OnPlayerConnect(Player player)
    {
        player.AddComponent<Garage>();
        player.SendClientMessage("The inspector is on http://localhost:5075/");
    }
}
