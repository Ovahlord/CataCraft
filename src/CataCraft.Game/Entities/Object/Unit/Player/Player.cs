// This file is part of the CataCraft project, which is published under the MIT license.

using System.Numerics;
using CataCraft.Database.Game;
using CataCraft.Database.Game.Entities;
using CataCraft.Database.Realm.Entities;
using CataCraft.DBC;
using CataCraft.DBC.Model;
using CataCraft.Game.Entities.Object.Item.Container;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;

namespace CataCraft.Game.Entities.Object.Unit.Player;

public sealed class Player : Unit
{
    // Properties
    public GameSession? Session { get; set; }
    public List<WowObject> NewObjects { get; } = [];
    public List<WowObject> OutOfRangeObjects { get; } = [];
    public List<WowObject> VisibleObjects { get; } = [];
    public Inventory Inventory { get; }
    public VisibleItemEntry VisibleItems { get; }
    public VisibleItemEnchantment VisibleItemEnchantments { get; }

    #region Update Field Accessors

    public byte SkinId
    {
        get => GetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 0);
        set => SetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 0, value);
    }

    public byte FaceId
    {
        get => GetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 1);
        set => SetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 1, value);
    }

    public byte HairStyleId
    {
        get => GetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 2);
        set => SetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 2, value);
    }

    public byte HairColorId
    {
        get => GetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 3);
        set => SetUInt8Value(EPlayerFields.PLAYER_BYTES, 0, 3, value);
    }

    public byte FacialHairStyleId
    {
        get => GetUInt8Value(EPlayerFields.PLAYER_BYTES_2, 0, 0);
        set => SetUInt8Value(EPlayerFields.PLAYER_BYTES_2, 0, 0, value);
    }

    public UnitSex PlayerSex
    {
        get => (UnitSex)GetUInt8Value(EPlayerFields.PLAYER_BYTES_3, 0, 0);
        set => SetUInt8Value(EPlayerFields.PLAYER_BYTES_3, 0, 0, (byte)value);
    }

    public byte MaxLevel
    {
        get => (byte)GetUInt32Value(EPlayerFields.PLAYER_FIELD_MAX_LEVEL, 0);
        set => SetUInt32Value(EPlayerFields.PLAYER_FIELD_MAX_LEVEL, 0, value);
    }

    public int Xp
    {
        get => GetInt32Value(EPlayerFields.PLAYER_XP, 0);
        set => SetInt32Value(EPlayerFields.PLAYER_XP, 0, value);
    }

    public int NextLevelXp
    {
        get => GetInt32Value(EPlayerFields.PLAYER_NEXT_LEVEL_XP, 0);
        set => SetInt32Value(EPlayerFields.PLAYER_NEXT_LEVEL_XP, 0, value);
    }

    public int RestStateExperience
    {
        get => GetInt32Value(EPlayerFields.PLAYER_REST_STATE_EXPERIENCE, 0);
        set => SetInt32Value(EPlayerFields.PLAYER_REST_STATE_EXPERIENCE, 0, value);
    }

    public int WatchedFactionIndex
    {
        get => GetInt32Value(EPlayerFields.PLAYER_FIELD_WATCHED_FACTION_INDEX, 0);
        set => SetInt32Value(EPlayerFields.PLAYER_FIELD_WATCHED_FACTION_INDEX, 0, value);
    }

    #endregion // Update Field accessors

    public Player(WowGuid guid) : base(guid, (int)EPlayerFields.PLAYER_END, UpdateFieldConstants.SPlayerVisibilityFlags)
    {
        ObjectType |= TypeMask.Player;
        Inventory = new Inventory(this);
        VisibleItems = new VisibleItemEntry(this);
        VisibleItemEnchantments = new VisibleItemEnchantment(this);
    }

    public void InitializeFromData(Character characterDbData)
    {
        if (!DBCManager.SChrRacesStore.TryGetValue(characterDbData.RaceId, out ChrRacesEntry? race))
            throw new NullReferenceException($"No record found in ChrRaces.dbc for RaceId {characterDbData.RaceId}");

        Sex = (UnitSex)characterDbData.SexId;
        PlayerSex = (UnitSex)characterDbData.SexId;
        FaceId = characterDbData.FaceId;
        SkinId = characterDbData.SkinId;
        HairStyleId = characterDbData.HairStyleId;
        HairColorId = characterDbData.HairColorId;
        FacialHairStyleId = characterDbData.FacialHairStyleId;

        Level = characterDbData.Stats.ExperienceLevel;
        Xp = characterDbData.Stats.Experience;
        RestStateExperience = 0;
        if (GameDbCache.RequiredXpForLevels.TryGetValue(Level, out RequiredXpForLevel? requiredXpForLevel))
            NextLevelXp = requiredXpForLevel.RequiredXp;

        MaxLevel = 85;
        Race = (ChrRace)characterDbData.RaceId;
        Class = (ChrClass)characterDbData.ClassId;
        Flags = UnitFlags.PlayerControlled;
        Flags2 = UnitFlags2.RegeneratePower;
        MaxHealth = 100;
        Health = 100;
        BoundingRadius = 1f;
        CombatReach = 1f;
        HoverHeight = 1f;
        WatchedFactionIndex = -1;

        MovementStatus.Position = new Vector3(characterDbData.Stats.PositionX, characterDbData.Stats.PositionY, characterDbData.Stats.PositionZ);
        MovementStatus.Facing = characterDbData.Stats.Facing;

        foreach (CharacterInventory inventoryItem in characterDbData.Inventory)
        {
            if (DBCManager.SItemSparseStore.TryGetValue(inventoryItem.Item.ItemId, out ItemSparseEntry? itemSparseEntry))
            {
                Item.Item item;
                if ((InventoryType)itemSparseEntry.InventoryType == InventoryType.Bag)
                {
                    Container container = EntityFactory.CreateContainer(inventoryItem.ItemInstanceId, inventoryItem.Item.ItemId);
                    container.NumSlots = (int)itemSparseEntry.ContainerSlots;
                    item = container;
                }
                else
                    item = EntityFactory.CreateItem(inventoryItem.ItemInstanceId, inventoryItem.Item.ItemId);

                item.Owner = Guid;
                item.Entry = inventoryItem.Item.ItemId;
                item.StackCount = inventoryItem.Item.Stacks;

                Inventory.EquipItem(item, (InventorySlot)inventoryItem.InventorySlot);
                NewObjects.Add(item);
            }
        }

        // The player can always see himself
        NewObjects.Add(this);

        FactionTemplateId = (uint)race.FactionID;
        if (Sex == UnitSex.Male)
        {
            DisplayId = (uint)race.MaleDisplayID;
            NativeDisplayId = (uint)race.MaleDisplayID;
        }
        else
        {
            DisplayId = (uint)race.FemaleDisplayID;
            NativeDisplayId = (uint)race.FemaleDisplayID;
        }

        Powers.Initialize();
    }

    public override void Update()
    {
    }

    public override void Heartbeat()
    {
    }
}
