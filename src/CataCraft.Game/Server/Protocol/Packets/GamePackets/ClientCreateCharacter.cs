// This file is part of the CataCraft project, which is published under the MIT license.

using CataCraft.Core.Server.Networking;
using CataCraft.Core.Server.Protocol.Packets;
using CataCraft.Database.Game;
using CataCraft.Database.Game.Entities;
using CataCraft.Database.Realm;
using CataCraft.Database.Realm.Entities;
using CataCraft.DBC;
using CataCraft.DBC.Model;
using CataCraft.Game.Enums;
using CataCraft.Game.Server.Networking;
using Microsoft.EntityFrameworkCore;

namespace CataCraft.Game.Server.Protocol.Packets.GamePackets;

public class ClientCreateCharacter : IClientPacket<ClientCreateCharacter>
{
    public string Name { get; private set; } = string.Empty;
    public byte RaceID { get; private set; }
    public byte ClassID { get; private set; }
    public byte SexID { get; private set; }
    public byte SkinID { get; private set; }
    public byte FaceID { get; private set; }
    public byte HairStyleID { get; private set; }
    public byte HairColorID { get; private set; }
    public byte FacialHairStyleID { get; private set; }
    public byte OutfitID { get; private set; }

    private const int MaxCharactersPerRealm   = 10;
    private const int MaxCharactersPerAccount = 50;

    public void Read(ref ClientPacketReader reader)
    {
        Name = reader.ReadCString();
        RaceID = reader.ReadUInt8();
        ClassID = reader.ReadUInt8();
        SexID = reader.ReadUInt8();
        SkinID = reader.ReadUInt8();
        FaceID = reader.ReadUInt8();
        HairStyleID = reader.ReadUInt8();
        HairColorID = reader.ReadUInt8();
        FacialHairStyleID = reader.ReadUInt8();
        OutfitID = reader.ReadUInt8();
    }

    public async ValueTask HandlePacket(WowSession session)
    {
        if (session is not GameSession gameSession)
        {
            session.Close();
            return;
        }

        // Check for a valid race and class selection
        if (!DBCManager.SChrRacesStore.ContainsKey(RaceID) || !DBCManager.SChrClassesStore.ContainsKey(ClassID))
        {
            SendCharCreateResponse(ResponseCodes.CharCreateError, gameSession);
            return;
        }

        // Determine the starting location
        CharacterStartPosition? startPosition = GameDbCache.CharacterStartPositions
            .FirstOrDefault(p => p.ClassId == ClassID && p.RaceId == RaceID);

        if (startPosition == null)
        {
            SendCharCreateResponse(ResponseCodes.CharCreateError, gameSession);
            return;
        }

        await using RealmDbContext realmDb = new();
        if (await realmDb.Characters.Where(rc => rc.GameAccountId == session.GameAccountId).CountAsync() >= MaxCharactersPerAccount)
        {
            SendCharCreateResponse(ResponseCodes.CharCreateAccountLimit, gameSession);
            return;
        }

        List<Character> realmCharacters = await realmDb.Characters
            .Where(rc => rc.RealmId == gameSession.Realm.RealmId &&
                         rc.GameAccountId == session.GameAccountId)
            .ToListAsync();

        // Disable character creation in locked realms for accounts who don't have an account yet
        if (realmCharacters.Count == 0 && gameSession.Realm.LockedForNewPlayers)
        {
            SendCharCreateResponse(ResponseCodes.CharCreateOnlyExisting, gameSession);
            return;
        }

        // Enforce the character limit
        if (realmCharacters.Count >= MaxCharactersPerRealm)
        {
            SendCharCreateResponse(ResponseCodes.CharCreateServerLimit, gameSession);
            return;
        }

        // Normalize the account name
        Name = char.ToUpperInvariant(Name[0]) + Name.Substring(1).ToLowerInvariant();
        if (await realmDb.Characters.AnyAsync(c => c.Name.Equals(Name)))
        {
            SendCharCreateResponse(ResponseCodes.CharCreateNameInUse, gameSession);
            return;
        }

        // Calculate the list position
        byte listPosition = 1;
        if (realmCharacters.Count > 0)
        {
            listPosition = realmCharacters.Max(rc => rc.ListPositionIndex);
            listPosition += 1;
        }

        // Prepare the database entries
        CharacterStats characterStats = new()
        {
            MapId = startPosition.MapId,
            PositionX = startPosition.PositionX,
            PositionY = startPosition.PositionY,
            PositionZ = startPosition.PositionZ,
            Facing = startPosition.Facing
        };

        Character character = new()
        {
            RealmId =  gameSession.Realm.RealmId,
            GameAccountId = session.GameAccountId,
            ListPositionIndex = listPosition,
            Name = Name,
            RaceId = RaceID,
            ClassId = ClassID,
            SexId = SexID,
            HairStyleId = HairStyleID,
            HairColorId = HairColorID,
            FacialHairStyleId = FacialHairStyleID,
            FaceId = FaceID,
            Stats = characterStats,
        };

        // Create the starting outfit
        CreateStartingInventory(character);

        realmDb.Characters.Add(character);

        try
        {
            int affectedRows = await realmDb.SaveChangesAsync();
            if (affectedRows == 0)
                SendCharCreateResponse(ResponseCodes.CharCreateFailed, gameSession);
            else
                SendCharCreateResponse(ResponseCodes.CharCreateSuccess, gameSession);
        }
        catch (Exception)
        {
            SendCharCreateResponse(ResponseCodes.CharCreateFailed, gameSession);
        }
    }

    private static void SendCharCreateResponse(ResponseCodes response, GameSession session)
    {
        ServerCreateChar createChar = new(response);
        session.EnqueuePacket(ref createChar);
    }

    private void CreateStartingInventory(Character characterDbEntry)
    {
        CharStartOutfitEntry? startOutfitEntry = DBCManager.SCharStartOutfitStore.Values
            .FirstOrDefault(o => o.ClassID == ClassID &&
                                 o.RaceID == RaceID &&
                                 o.SexID == SexID);

        if (startOutfitEntry == null)
            return;

        int currentBackpackSlot = (int)InventorySlot.ItemStart;
        int currentRingSlot = (int)InventorySlot.Finger1;
        int currentBagSlot = (int)InventorySlot.Bag1;
        int currentWeaponSlot = (int)InventorySlot.Mainhand;
        int currentTrinketSlot = (int)InventorySlot.Trinket1;

        for (int i = 0; i < startOutfitEntry.ItemID.Length; ++i)
        {
            if (startOutfitEntry.ItemID[i] <= 0 ||
                !DBCManager.SItemStore.TryGetValue(startOutfitEntry.ItemID[i], out ItemEntry? itemEntry) ||
                !DBCManager.SItemSparseStore.TryGetValue(startOutfitEntry.ItemID[i], out ItemSparseEntry? itemSparseEntry))
                continue;

            int itemSlot = -1;

            switch ((InventoryType)itemEntry.InventoryType)
            {
                case InventoryType.NonEquip:
                    itemSlot = currentBackpackSlot++;
                    break;
                case InventoryType.Chest:
                case InventoryType.Robe:
                    itemSlot = (int)InventorySlot.Chest;
                    break;
                case InventoryType.Body:
                    itemSlot = (int)InventorySlot.Body;
                    break;
                case InventoryType.Feet:
                    itemSlot = (int)InventorySlot.Feet;
                    break;
                case InventoryType.Legs:
                    itemSlot = (int)InventorySlot.Legs;
                    break;
                case InventoryType.Hands:
                    itemSlot = (int)InventorySlot.Hands;
                    break;
                case InventoryType.Shoulders:
                    itemSlot = (int)InventorySlot.Shoulders;
                    break;
                case InventoryType.Bag:
                    itemSlot = currentBagSlot++;
                    break;
                case InventoryType.Wrists:
                    itemSlot = (int)InventorySlot.Wrists;
                    break;
                case InventoryType.Head:
                    itemSlot = (int)InventorySlot.Head;
                    break;
                case InventoryType.Waist:
                    itemSlot = (int)InventorySlot.Waist;
                    break;
                case InventoryType.Neck:
                    itemSlot = (int)InventorySlot.Neck;
                    break;
                case InventoryType.Cloak:
                    itemSlot = (int)InventorySlot.Back;
                    break;
                case InventoryType.Weapon:
                    itemSlot = currentWeaponSlot++;
                    break;
                case InventoryType.Trinket:
                    itemSlot = currentTrinketSlot++;
                    break;
                case InventoryType.Tabard:
                    itemSlot = (int)InventorySlot.Tabard;
                    break;
                case InventoryType.WeaponMainhand:
                case InventoryType.TwoHandedWeapon:
                    itemSlot = (int)InventorySlot.Mainhand;
                    break;
                case InventoryType.WeaponOffhand:
                case InventoryType.Holdable:
                case InventoryType.Shield:
                    itemSlot = (int)InventorySlot.Offhand;
                    break;
                case InventoryType.Finger:
                    itemSlot = currentRingSlot++;
                    break;
                case InventoryType.Ranged:
                case InventoryType.Thrown:
                case InventoryType.RangedRight:
                    itemSlot = (int)InventorySlot.Ranged;
                    break;
                case InventoryType.Relic:
                    itemSlot = (int)InventorySlot.Ranged;
                    break;
                default:
                    break;
            }

            if (itemSlot != -1)
            {
                ItemInstance item = new()
                {
                    Id = 0,
                    ItemId = (int)itemEntry.ID,
                    ItemDisplayId = itemEntry.DisplayInfoID,
                    Stacks = itemSparseEntry.Stackable
                };

                CharacterInventory inventoryItem = new()
                {
                    InventorySlot = itemSlot,
                    Character =  characterDbEntry,
                    Item = item
                };

                characterDbEntry.Inventory.Add(inventoryItem);
            }
        }
    }
}
