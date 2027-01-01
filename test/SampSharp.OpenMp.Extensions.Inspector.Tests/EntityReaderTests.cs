namespace SampSharp.Entities.Extensions.Inspector.Tests;

public class EntityReaderTests
{
    private readonly IEntityManager _manager = Fakes.CreateEntityManager();
    private readonly EntityReader _reader;

    public EntityReaderTests()
    {
        _reader = new EntityReader(_manager);
    }

    [Fact]
    public void ReadChildren_should_return_one_level_with_child_counts()
    {
        var parent = AddWallet();
        AddWallet(parent);

        var root = _reader.ReadChildren(null)!.Items.ShouldHaveSingleItem();

        root.ChildCount.ShouldBe(1);
        _reader.ReadChildren(root.Handle)!.Items.ShouldHaveSingleItem().ChildCount.ShouldBe(0);
    }

    [Fact]
    public void ReadChildren_should_limit_the_items_and_report_the_total()
    {
        AddWallet();
        AddWallet();
        AddWallet();

        var list = _reader.ReadChildren(null, 2)!;

        list.Items.Length.ShouldBe(2);
        list.Total.ShouldBe(3);
    }

    [Fact]
    public void ReadEntity_should_list_properties_private_fields_and_errors()
    {
        AddWallet();

        var members = Details().Components[0].Members;

        members.ShouldContain(x => x.Name == "Money" && x.Value == "5000" && x.Editable);
        members.ShouldContain(x => x.Name == "_secret" && x.Value == "hunter" && !x.Editable);
        members.ShouldContain(x => x.Name == "Frozen" && !x.Editable);
        members.ShouldContain(x => x.Name == "Broken" && x.Error && x.Value.Contains("broken"));
        members.ShouldContain(x => x.Name == "Payday" && x.Options!.Contains("Monday"));
        members.ShouldNotContain(x => x.Name.Contains("k__BackingField"));
    }

    [Fact]
    public void ReadEntity_should_include_the_path_to_the_root()
    {
        var parent = AddWallet();
        AddWallet(parent);

        var root = _reader.ReadChildren(null)!.Items[0];
        var child = _reader.ReadChildren(root.Handle)!.Items[0];

        _reader.ReadEntity(child.Handle)!.Path.ShouldHaveSingleItem().Handle.ShouldBe(root.Handle);
    }

    [Fact]
    public void ReadEntity_should_return_null_for_a_destroyed_entity()
    {
        var entity = AddWallet();
        var handle = _reader.ReadChildren(null)!.Items[0].Handle;

        _manager.Destroy(entity);

        _reader.ReadEntity(handle).ShouldBeNull();
    }

    [Theory]
    [InlineData("wall")]
    [InlineData("HUNTER")]
    [InlineData("5000")]
    public void Search_should_match_type_and_value(string query)
    {
        AddWallet();

        _reader.Search(query).ShouldHaveSingleItem();
    }

    [Fact]
    public void Search_should_filter_by_component_type()
    {
        AddWallet();

        _reader.Search("", typeof(Wallet).FullName).ShouldHaveSingleItem();
        _reader.Search("", "Other").ShouldBeEmpty();
    }

    private EntityDetails Details()
    {
        return _reader.ReadEntity(_reader.ReadChildren(null)!.Items[0].Handle)!;
    }

    private EntityId AddWallet(EntityId parent = default)
    {
        var entity = EntityId.NewEntityId();
        _manager.AddComponent<Wallet>(entity, parent);
        return entity;
    }
}
