using System.Collections.Generic;
using System.Reflection;
using System.Text;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using RiftSurvivors.UI;
using UnityEngine;

if (!Application.isPlaying) return "not playing";

var sb = new StringBuilder();
GameDirector director = GameDirector.I;
PixelStage stage = Object.FindAnyObjectByType<PixelStage>();

// --- 1. pixel scale switching ---
float savedMaster = GameSettings.Master, savedMusic = GameSettings.Music, savedSfx = GameSettings.Sfx;
int savedPixel = GameSettings.PixelScale;
bool savedFullscreen = GameSettings.Fullscreen;

stage.SetLevel(0);
RenderTexture low = stage.CurrentTexture;
int lowHeight = low.height;
stage.SetLevel(2);
RenderTexture high = stage.CurrentTexture;
sb.AppendLine("pixel LOW h=" + lowHeight + " -> HIGH h=" + high.height + " oldDestroyed=" + (low == null));
stage.SetLevel(1);
RenderTexture medium = stage.CurrentTexture;
sb.AppendLine("pixel MEDIUM h=" + medium.height + " prevDestroyed=" + (high == null) + " w=" + medium.width + " screen=" + Screen.width + "x" + Screen.height);

// --- 2. settings save + simulated reload ---
GameSettings.Master = 0.5f;
GameSettings.Music = 0.2f;
GameSettings.Sfx = 0.4f;
GameSettings.PixelScale = 2;
GameSettings.Fullscreen = true;
GameSettings.Save();
GameSettings.Master = 1f;
GameSettings.Music = 0.32f;
GameSettings.Sfx = 1f;
GameSettings.PixelScale = 1;
GameSettings.Fullscreen = false;
GameSettings.Load();
sb.AppendLine("settings reloaded: master=" + GameSettings.Master + " music=" + GameSettings.Music + " sfx=" + GameSettings.Sfx + " pixel=" + GameSettings.PixelScale + " fullscreen=" + GameSettings.Fullscreen);

// --- 3. fullscreen toggle ---
bool before = Screen.fullScreen;
Screen.fullScreen = !before;
sb.AppendLine("fullscreen " + before + " -> " + Screen.fullScreen);
Screen.fullScreen = before;

// restore settings
GameSettings.Master = savedMaster;
GameSettings.Music = savedMusic;
GameSettings.Sfx = savedSfx;
GameSettings.PixelScale = savedPixel;
GameSettings.Fullscreen = savedFullscreen;
GameSettings.Save();
GameSettings.Apply(null, stage);

// --- 4. mouse click path: main menu SETTINGS row ---
MethodInfo enterMenu = typeof(GameDirector).GetMethod("EnterMenu", BindingFlags.NonPublic | BindingFlags.Instance);
enterMenu.Invoke(director, null);
FieldInfo menuScreen = typeof(GameDirector).GetField("_menuScreen", BindingFlags.NonPublic | BindingFlags.Instance);
UiClickRelay mainRow = null;
foreach (UiClickRelay relay in Object.FindObjectsByType<UiClickRelay>(FindObjectsInactive.Exclude))
    if (relay.name == "Main4") mainRow = relay;
if (mainRow != null) mainRow.OnClick?.Invoke();
sb.AppendLine("click Main4 -> screen " + menuScreen.GetValue(director) + " (expect Settings)");

MethodInfo show = typeof(GameDirector).GetMethod("ShowMenuScreen", BindingFlags.NonPublic | BindingFlags.Instance);
show.Invoke(director, new object[] { UiScreen.Main });

// --- 5. start run, force level-up, click an offer card ---
MethodInfo startRun = typeof(GameDirector).GetMethod("StartRun", BindingFlags.NonPublic | BindingFlags.Instance);
startRun.Invoke(director, null);
MethodInfo begin = typeof(GameDirector).GetMethod("BeginLevelUp", BindingFlags.NonPublic | BindingFlags.Instance);
begin.Invoke(director, null);
UiClickRelay card = null;
foreach (UiClickRelay relay in Object.FindObjectsByType<UiClickRelay>(FindObjectsInactive.Exclude))
    if (relay.name == "Card0") card = relay;
if (card != null) card.OnClick?.Invoke();
sb.AppendLine("click Card0 -> state " + director.Current + " (expect Playing)");

return sb.ToString();
