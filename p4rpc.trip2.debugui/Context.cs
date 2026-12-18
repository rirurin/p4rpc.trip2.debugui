using Reloaded.Hooks.Definitions;
using Reloaded.Mod.Interfaces;
using SharedScans.Interfaces;
using UE.Toolkit.Interfaces;
using UnrealEssentials.Interfaces;

namespace p4rpc.trip2.debugui;

public class Context(IModLoader modLoader, IReloadedHooks hooks, IModConfig modConfig, ISharedScans sharedScans, 
    IUnrealEssentials unrealEssentials, IUnrealObjects unrealObjects, IUnrealClasses unrealClasses,
    IUnrealState unrealState)
{
    internal IModLoader ModLoader { get; init; } = modLoader;
    internal IReloadedHooks Hooks { get; init; } = hooks;
    internal IModConfig ModConfig { get; init; } = modConfig;
    internal ISharedScans SharedScans { get; init; } = sharedScans;
    internal IUnrealEssentials UnrealEssentials { get; init; } = unrealEssentials;
    internal IUnrealObjects UnrealObjects { get; init; } = unrealObjects;
    internal IUnrealClasses UnrealClasses { get; init; } = unrealClasses;
    internal IUnrealState UnrealState { get; init; } = unrealState;
}