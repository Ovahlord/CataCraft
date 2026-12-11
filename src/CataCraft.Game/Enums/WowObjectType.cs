// This file is part of the CataCraft project, which is published under the MIT license.

namespace CataCraft.Game.Enums;

/// <summary>
/// The type of entity which will be instantiated clientside when sent in SMSG_UPDATE_OBJECT
/// </summary>
public enum WowObjectType
{
    Object        = 0,
    Item          = 1,
    Container     = 2,
    Unit          = 3,
    Player        = 4,
    GameObject    = 5,
    DynamicObject = 6,
    Corpse        = 7,
    AreaTrigger   = 8
}
