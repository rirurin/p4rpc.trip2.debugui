using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using Reloaded.Hooks.Definitions.X64;
using riri.yamlscans;
using riri.yamlscans.ReloadedII;
using RyoTune.Reloaded;
using UE.Toolkit.Core.Types.Unreal.UE5_4_4;
using UE.Toolkit.Interfaces;
using YamlDotNet.RepresentationModel;

namespace p4rpc.trip2.debugui;

public class Tick
{
    private Context Context;
    private GuiState GuiState;
    private SHFunction2<UGameEngine_Tick> _UGameEngine_Tick;
    
    [Function(CallingConventions.Microsoft)]
    private delegate byte UGameEngine_Tick(nint self, float DeltaSeconds, byte bIdleMode);

    private void NewFrameActive(float deltaTime)
    {
        InteropState Interop;
        List<WindowState> WindowStatesList = [];
        List<AppState> AppStatesList = [];
        List<ButtonState> ButtonStatesList = [];
        
        foreach (var App in GuiState.Programs.Values)
        {
            var AppHash = (uint)App.Name.GetHashCode();
            Trip2DebugGui.Apps.Add(AppHash, App);
            AppStatesList.Add(new AppState(
                Marshal.StringToHGlobalUni(App.Name), AppHash));
            foreach (var (Name, Action) in App.Buttons)
            {
                var ButtonHash = ((ulong)AppHash << 0x20) | (uint)Name.GetHashCode();
                Trip2DebugGui.Buttons.Add(ButtonHash, Action);
                ButtonStatesList.Add(new ButtonState(
                    Marshal.StringToHGlobalUni(Name), ButtonHash));
            }
            foreach (var Window in App.Windows)
            {
                var WindowHash = ((ulong)AppHash << 0x20) | (uint)Window.Title.GetHashCode();
                Trip2DebugGui.Windows.Add(WindowHash, Window);
                WindowStatesList.Add(new WindowState(
                    Marshal.StringToHGlobalUni(Window.Title), 
                    WindowHash, 
                    Window.StartSize, 
                    Window.StartPos,
                    Window.CanClose
                    ));
            }
        }
        unsafe
        {
            fixed (WindowState* pWindowStatesArray = WindowStatesList.ToArray())
            {
                fixed (AppState* pAppStatesArray = AppStatesList.ToArray())
                {
                    fixed (ButtonState* pButtonStatesArray = ButtonStatesList.ToArray())
                    {
                        Interop.Windows.Entries = pWindowStatesArray;
                        Interop.Windows.Length = WindowStatesList.Count;

                        Interop.Apps.Entries = pAppStatesArray;
                        Interop.Apps.Length = AppStatesList.Count;
                        
                        Interop.Buttons.Entries = pButtonStatesArray;
                        Interop.Buttons.Length = ButtonStatesList.Count;
                        
                        Trip2DebugGui.set_interop_state(&Interop);
                        Trip2DebugGui.new_frame_ui();
                    
                        Trip2DebugGui.Windows.Clear();
                        Trip2DebugGui.Apps.Clear();
                        Trip2DebugGui.Buttons.Clear();   
                    }
                }
            }   
        }

        foreach (var Program in GuiState.Programs.Values)
            Program.Tick(deltaTime);
    }
    

    private static void NewFrameInactive() => Trip2DebugGui.new_frame_ui();

    private byte UGameEngine_TickImpl(nint self, float DeltaSeconds, byte bIdleMode)
    {
        if (Trip2DebugGui.check_imgui_running() != 0) NewFrameActive(DeltaSeconds);
        else NewFrameInactive();
        return _UGameEngine_Tick.Hook!.OriginalFunction(self, DeltaSeconds, bIdleMode);
    }

    private bool TryGetTargetYaml(out string result)
    {
        result = Path.Join(
            Context.ModLoader.GetDirectoryForModId(Context.ModConfig.ModId), "Project", Context.ModConfig.ModId, "Offsets", $"{Project.Instance.AppId}.yaml");
        if (File.Exists(result)) return true;
        var engineFile =
            $"UE{Context.UnrealEssentials.GetEngineVersion()["++UE5+Release-".Length..].Replace('.', '_')}.yaml";
        result = Path.Join(
            Context.ModLoader.GetDirectoryForModId(Context.ModConfig.ModId), "Project", Context.ModConfig.ModId, "Offsets", engineFile); 
        return File.Exists(result);
    }

    private bool TryGetGameEngineTickOffset(string path, out int offset)
    {
        offset = 0;
        var reader = new YamlStream();
        var stream = File.ReadAllText(path);
        if (string.IsNullOrEmpty(stream)) return false;
        reader.Load(new StringReader(stream));
        var root = reader.Documents[0].RootNode.Cast<YamlMappingNode>() 
                   ?? throw new Exception("Expected a mapping at the top-level");
        foreach (var (keyNode, valueNode) in root.Children)
        {
            var key = keyNode.Cast<YamlScalarNode>() ?? throw new Exception("Expected field key to be scalar");
            var value = valueNode.Cast<YamlScalarNode>() ?? throw new Exception("Expected field value to be scalar");
            if (key.Value == "UGameEngine_Tick")
            {
                offset = int.Parse(value.Value![2..], NumberStyles.HexNumber);
                return true;
            }
        }
        return false;
    }

    private unsafe void OnObjectLoadedTest(ToolkitUObject<UObjectBase> obj)
    {
        if (!Context.UnrealClasses.GetClassInfoFromName("UGameEngine", out var gameEngine))
        {
            Log.Error("Could not retrieve class information for UGameEngine, can not hook UI!");
            Context.UnrealObjects.OnObjectLoaded -= OnObjectLoadedTest;
            return;
        }

        if (gameEngine!.ClassDefaultObject == null) return;
        var funcPtr = *(nint*)(gameEngine!.ClassDefaultObject.VTable + TickOffset);
        Log.Information($"Found UGameEngine::Tick at 0x{funcPtr:x}");
        Context.SharedScans.Broadcast<UGameEngine_Tick>(funcPtr);
        Context.UnrealObjects.OnObjectLoaded -= OnObjectLoadedTest;
    }

    private int TickOffset = -1;

    private bool SetTickOffset()
    {
        if (!TryGetTargetYaml(out var yamlPath))
        {
            Log.Error($"Missing YAML for the engine version! ({Context.UnrealEssentials.GetEngineVersion()})");
            return false;
        }
        if (!TryGetGameEngineTickOffset(yamlPath, out TickOffset))
        {
            Log.Error("Could not find UGameEngine::Tick in engine YAML!");
            return false;
        }
        return true;
    }

    public Tick(Context context, GuiState guiState)
    {
        Context = context;
        GuiState = guiState;
        _UGameEngine_Tick = new(UGameEngine_TickImpl);
        if (SetTickOffset())
        {
            Log.Information($"Offset is 0x{TickOffset:x}");
            Context.UnrealObjects.OnObjectLoaded += OnObjectLoadedTest;
        }
    }
}