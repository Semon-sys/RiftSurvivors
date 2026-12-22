#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using RiftSurvivors.Content;
using RiftSurvivors.Core;
using RiftSurvivors.Fx;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Systems;
using RiftSurvivors.UI;
using RiftSurvivors.Visuals;
using RiftSurvivors.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Profiling;
using Object = UnityEngine.Object;

namespace RiftSurvivors.EditorTools
{
    /// <summary>
    /// Operation Total Audit harness. Static entry points run headless through
    /// -executeMethod and write measured JSON to Temp/; the live entry point drives
    /// Play Mode through EditorApplication.update and captures 1920x1080 screenshots.
    /// Diagnostic only: it never edits gameplay, UI, terrain, model or audio files.
    /// </summary>
    public static class MegaQaSuite
    {
        static readonly StringBuilder Json = new StringBuilder();
        static readonly List<string> Findings = new List<string>();
        // Temp/ is wiped when the batch-mode Editor exits, so machine-readable evidence
        // goes to Logs/ (ignored by git) - the spec's Temp/ path is documented as adapted.
        static string OutputPath => "Logs/mega_qa_static.json";

        static void L(string message)
        {
            Findings.Add(message);
            Debug.Log("[MEGA-QA] " + message);
        }

        // ------------------------------------------------------------------ JSON

        static string Esc(string value)
        {
            if (value == null) return "null";
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "") + "\"";
        }

        static void Begin(string key) { Json.Append("  ").Append(Esc(key)).Append(": [\n"); }
        static void End(bool last = false) { Json.Append("  ]").Append(last ? "\n" : ",\n"); }
        static void Item(string value, bool last = false) { Json.Append("    ").Append(value).Append(last ? "\n" : ",\n"); }

        // ------------------------------------------------------------- pre-flight

        static IEnumerable<string> ScriptFiles() =>
            Directory.GetFiles("Assets/Rift/Scripts", "*.cs", SearchOption.AllDirectories);

        static IEnumerable<string> UiFiles() =>
            Directory.GetFiles("Assets/Rift/Scripts/UI", "*.cs", SearchOption.AllDirectories);

        static string Relative(string path) => path.Replace('\\', '/');

        static int LineOf(string text, int index)
        {
            int line = 1;
            for (int i = 0; i < index && i < text.Length; i++) if (text[i] == '\n') line++;
            return line;
        }

        sealed class MegaWait
        {
            public readonly float Seconds;
            public MegaWait(float seconds) { Seconds = seconds; }
        }

        static Hud HudInstance => Object.FindFirstObjectByType<Hud>();

        // ------------------------------------------------- reflection utilities

        public static void InvokePrivate(object target, string method, params object[] args)
        {
            if (target == null) throw new NullReferenceException("InvokePrivate target is null for " + method);
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            info.Invoke(target, args);
        }

        public static object InvokePrivateResult(object target, string method, params object[] args)
        {
            if (target == null) throw new NullReferenceException("InvokePrivateResult target is null for " + method);
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new MissingMethodException(target.GetType().Name, method);
            return info.Invoke(target, args);
        }

        public static T Field<T>(object target, string field)
        {
            if (target == null) throw new NullReferenceException("Field target is null for " + field);
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            FieldInfo info = target.GetType().GetField(field, flags);
            if (info != null) return (T)info.GetValue(target);
            PropertyInfo property = target.GetType().GetProperty(field, flags);
            if (property != null) return (T)property.GetValue(target);
            throw new MissingFieldException(target.GetType().Name, field);
        }

        public static void SetField(object target, string field, object value)
        {
            if (target == null) throw new NullReferenceException("SetField target is null for " + field);
            FieldInfo info = target.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) throw new MissingFieldException(target.GetType().Name, field);
            info.SetValue(target, value);
        }

        public static Type FindType(string simpleName)
        {
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type[] types;
                try { types = assembly.GetTypes(); }
                catch (ReflectionTypeLoadException) { continue; }
                foreach (Type type in types)
                    if (type.Name == simpleName) return type;
            }
            return null;
        }

        // ------------------------------------------------------------------ main

        [MenuItem("Rift Survivors/Mega QA/Run Static Audit")]
        public static void RunStaticAudit()
        {
            Findings.Clear();
            Json.Clear();
            Json.Append("{\n");

            LolPurgeScan();
            ContentInventory();
            PacingAndXpTable();
            AudioAudit();
            UiPolicyAudit();
            GameSettingsWiring();
            ModelMetadataAudit();
            TextureFilterAudit();
            HotPathScan();
            InvariantAudit();

            Json.Append("  \"findings\": [\n");
            for (int i = 0; i < Findings.Count; i++)
                Json.Append("    ").Append(Esc(Findings[i])).Append(i == Findings.Count - 1 ? "\n" : ",\n");
            Json.Append("  ]\n}\n");

            Directory.CreateDirectory("Temp");
            File.WriteAllText(OutputPath, Json.ToString());
            Debug.Log("[MEGA-QA] static audit written to " + OutputPath + " (" + Findings.Count + " findings)");
        }

        // ---------------------------------------------------------- 1A: LoL purge

        static readonly string[] LolTerms =
        {
            "AbilityRunner", "AbilityBarView", "ChampionKit", "Summoner", "Keystone",
            "Forge", "Recall", "DrakeDirector", "ElementalDrake", "JungleCamp",
            "StealthBrush", "RiftPit", "AbilityHaste", "PixelScale"
        };

        static void LolPurgeScan()
        {
            Begin("lolPurge");
            int total = 0;
            foreach (string file in ScriptFiles().OrderBy(f => f))
            {
                if (Path.GetFileName(file) == "MegaQaSuite.cs") continue;
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (string term in LolTerms)
                    {
                        if (lines[i].IndexOf(term, StringComparison.Ordinal) < 0) continue;
                        string text = lines[i].Trim().Replace("\"", "'");
                        if (text.Length > 160) text = text.Substring(0, 160);
                        Item("{\"file\":" + Esc(Relative(file)) + ",\"line\":" + (i + 1) +
                             ",\"term\":" + Esc(term) + ",\"text\":" + Esc(text) + "}");
                        total++;
                        break;
                    }
                }
            }
            End(true);
            L("LoL term hits in Scripts/**: " + total);
        }

        // --------------------------------------------------------- 1B: content

        static object StaticMember(string typeName, string member)
        {
            Type type = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                .FirstOrDefault(t => t.Name == typeName);
            if (type == null) return null;
            const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
            FieldInfo field = type.GetField(member, flags);
            if (field != null) return field.GetValue(null);
            PropertyInfo property = type.GetProperty(member, flags);
            return property?.GetValue(null);
        }

        static int CountStaticList(string typeName, string member)
        {
            return StaticMember(typeName, member) is ICollection collection ? collection.Count : -1;
        }

        static void ContentInventory()
        {
            Begin("content");
            (string Type, string Member, string Label)[] tables =
            {
                ("CharacterDatabase", "All", "characters"),
                ("WeaponDatabase", "All", "weapons"),
                ("TomeDatabase", "All", "tomes"),
                ("ItemDatabase", "All", "items"),
                ("ForgeDatabase", "All", "forgeRecipes"),
                ("QuestDatabase", "All", "quests"),
                ("QuestCatalog", "All", "questEntries"),
                ("KeystoneDatabase", "All", "keystones"),
            };
            foreach ((string type, string member, string label) in tables)
            {
                int count = CountStaticList(type, member);
                L("content " + label + "=" + count + (count < 0 ? " (table missing)" : ""));
                Item("{\"table\":" + Esc(label) + ",\"count\":" + count + "}");
            }

            // duplicate ids across the primary databases
            foreach ((string Type, string Member, string Label) in tables)
            {
                if (StaticMember(Type, Member) is not IEnumerable list) continue;
                var ids = new List<string>();
                foreach (object entry in list)
                {
                    if (entry == null) continue;
                    PropertyInfo id = entry.GetType().GetProperty("Id") ?? entry.GetType().GetProperty("ItemId");
                    if (id != null) ids.Add(id.GetValue(entry) as string ?? "?");
                }
                foreach (IGrouping<string, string> group in ids.GroupBy(i => i).Where(g => g.Count() > 1))
                {
                    L("DUPLICATE ID " + Label + " -> " + group.Key + " x" + group.Count());
                    Item("{\"duplicateId\":" + Esc(Label + ":" + group.Key) + ",\"count\":" + group.Count() + "}");
                }
            }

            Type biome = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                .FirstOrDefault(t => t.Name == "BiomeId");
            L("biomes: " + (biome != null ? string.Join(",", Enum.GetNames(biome)) : "BiomeId type missing"));
            End(true);
        }

        // ------------------------------------------------------- 1B: pacing/XP

        static void PacingAndXpTable()
        {
            Begin("pacing");
            var wave = new WaveDirector();
            float last = 0f;
            foreach (float t in new[] { 0f, 30f, 60f, 90f, 120f, 180f, 240f, 300f, 420f, 480f, 600f, 630f })
            {
                wave.Tick(t - last, new System.Random(1), null);
                last = t;
                string row = "t=" + t + "s interval=" + wave.SpawnInterval.ToString("F3") +
                             " burst=" + wave.BurstSize +
                             " elite=" + wave.EliteChance.ToString("F3") +
                             " speed=" + wave.SpeedScale.ToString("F3") +
                             " hp=" + wave.HpScale.ToString("F3") +
                             " wave=" + wave.Wave;
                L(row);
                Item("{\"t\":" + t.ToString(CultureInfo.InvariantCulture) +
                     ",\"spawnInterval\":" + wave.SpawnInterval.ToString("F4", CultureInfo.InvariantCulture) +
                     ",\"burstSize\":" + wave.BurstSize +
                     ",\"eliteChance\":" + wave.EliteChance.ToString("F4", CultureInfo.InvariantCulture) +
                     ",\"speedScale\":" + wave.SpeedScale.ToString("F4", CultureInfo.InvariantCulture) +
                     ",\"hpScale\":" + wave.HpScale.ToString("F4", CultureInfo.InvariantCulture) + "}");
            }
            End();

            // scheduled stage events
            Begin("stageEvents");
            var timeline = new StageTimeline(1);
            float clock = 0f;
            foreach (float t in new[] { 0f, 30f, 60f, 90f, 120f, 150f, 180f, 240f, 300f, 420f, 480f, 600f, 630f })
            {
                clock = t;
                StageEvent? stageEvent = timeline.Consume(clock);
                if (stageEvent != null) { L("stage event t=" + t + " -> " + stageEvent); Item("{\"t\":" + t + ",\"event\":" + Esc(stageEvent.ToString()) + "}"); }
            }
            End();

            // XP curve
            Begin("xpCurve");
            var xp = new XpSystem();
            for (int level = 1; level <= 20; level++)
            {
                int need = xp.XpToNext;
                L("L" + level + " xpToNext=" + need);
                Item("{\"level\":" + level + ",\"xpToNext\":" + need + "}");
                xp.Add(need);
            }
            End(true);
        }

        // ------------------------------------------------------------- 1B: audio

        static void AudioAudit()
        {
            Begin("audio");
            var clips = Resources.LoadAll<AudioClip>("Audio");
            L("audio clips in Resources: " + clips.Length);
            foreach (AudioClip clip in clips.OrderBy(c => c.name))
            {
                Item("{\"clip\":" + Esc(clip.name) + ",\"length\":" + clip.length.ToString("F3", CultureInfo.InvariantCulture) +
                     ",\"frequency\":" + clip.frequency + ",\"channels\":" + clip.channels + "}");
            }
            End();

            // raw WAV analysis straight from disk
            Begin("wavFiles");
            foreach (string file in Directory.GetFiles("Assets/Rift/Resources/Audio", "*.wav", SearchOption.AllDirectories)
                         .OrderBy(f => f))
            {
                try
                {
                    WavInfo info = WavInfo.Read(file);
                    string flags = "";
                    if (info.PeakDbfs > -0.3f) flags += " CLIPPING";
                    if (Mathf.Abs(info.DcOffset) > 0.01f) flags += " DC";
                    L("wav " + Path.GetFileName(file) + " rate=" + info.SampleRate + " ch=" + info.Channels +
                      " dur=" + info.Duration.ToString("F2") + "s peak=" + info.PeakDbfs.ToString("F1") +
                      "dBFS dc=" + info.DcOffset.ToString("F4") + " loopDelta=" + info.LoopDelta.ToString("F4") + flags);
                    Item("{\"file\":" + Esc(Relative(file)) + ",\"sampleRate\":" + info.SampleRate +
                         ",\"channels\":" + info.Channels +
                         ",\"duration\":" + info.Duration.ToString("F3", CultureInfo.InvariantCulture) +
                         ",\"peakDbfs\":" + info.PeakDbfs.ToString("F2", CultureInfo.InvariantCulture) +
                         ",\"dcOffset\":" + info.DcOffset.ToString("F5", CultureInfo.InvariantCulture) +
                         ",\"loopDelta\":" + info.LoopDelta.ToString("F5", CultureInfo.InvariantCulture) + "}");
                }
                catch (Exception exception)
                {
                    L("wav FAILED " + file + ": " + exception.Message);
                }
            }
            End();

            Begin("audioDirectorApi");
            Type audio = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                .FirstOrDefault(t => t.Name == "AudioDirector");
            string[] wanted = { "Play", "PlayPitched", "PlayMusic", "SetMusicVolume", "SetSfxVolume", "DuckMusic", "StartLoop", "StopLoop", "SliderToVolume" };
            foreach (string name in wanted)
            {
                bool exists = audio != null && audio.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static)
                    .Any(m => m.Name == name);
                L("AudioDirector." + name + " = " + exists);
                Item("{\"method\":" + Esc(name) + ",\"exists\":" + (exists ? "true" : "false") + "}");
            }
            End(true);
        }

        sealed class WavInfo
        {
            public int SampleRate;
            public int Channels;
            public float Duration;
            public float PeakDbfs;
            public float DcOffset;
            public float LoopDelta;

            public static WavInfo Read(string path)
            {
                byte[] bytes = File.ReadAllBytes(path);
                if (bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF") throw new InvalidDataException("not RIFF");
                int channels = BitConverter.ToInt16(bytes, 22);
                int rate = BitConverter.ToInt32(bytes, 24);
                int bits = BitConverter.ToInt16(bytes, 34);
                if (bits != 16) throw new InvalidDataException("expected 16-bit PCM, got " + bits);

                int dataOffset = 44;
                while (dataOffset + 8 < bytes.Length && Encoding.ASCII.GetString(bytes, dataOffset, 4) != "data") dataOffset += 1;
                dataOffset += 8;
                int sampleCount = (bytes.Length - dataOffset) / 2;
                double sum = 0.0;
                double peak = 0.0;
                short first = 0, last = 0;
                for (int i = 0; i < sampleCount; i++)
                {
                    short sample = BitConverter.ToInt16(bytes, dataOffset + i * 2);
                    if (i == 0) first = sample;
                    last = sample;
                    double normalized = sample / 32768.0;
                    sum += normalized;
                    peak = Math.Max(peak, Math.Abs(normalized));
                }
                return new WavInfo
                {
                    SampleRate = rate,
                    Channels = channels,
                    Duration = sampleCount / (float)(rate * Math.Max(1, channels)),
                    PeakDbfs = peak > 0 ? (float)(20.0 * Math.Log10(peak)) : -120f,
                    DcOffset = (float)(sum / Math.Max(1, sampleCount)),
                    LoopDelta = Math.Abs(last - first) / 32768f
                };
            }
        }

        // --------------------------------------------------------------- 1C: UI

        static void UiPolicyAudit()
        {
            Begin("uiPolicy");
            var keyboardNav = new Regex(@"\b(upArrowKey|downArrowKey|leftArrowKey|rightArrowKey|wKey|aKey|sKey|dKey|enterKey|spaceKey)\b");
            foreach (string file in UiFiles().OrderBy(f => f))
            {
                string[] lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    Match match = keyboardNav.Match(lines[i]);
                    if (match.Success)
                        Item("{\"file\":" + Esc(Relative(file)) + ",\"line\":" + (i + 1) +
                             ",\"kind\":\"keyboardNav\",\"text\":" + Esc(lines[i].Trim()) + "}");
                }
            }

            string uiSource = string.Join("\n", UiFiles().Select(File.ReadAllText));
            Check("sendNavigationEvents", uiSource.Contains("sendNavigationEvents"));
            Check("Navigation.Mode.None", uiSource.Contains("Navigation.Mode.None") || uiSource.Contains("navigation.mode"));
            Check("ScrollRect", uiSource.Contains("ScrollRect"));
            Check("RectMask2D", uiSource.Contains("RectMask2D"));
            Check("targetGraphic", uiSource.Contains("targetGraphic"));
            Check("raycastTarget", uiSource.Contains("raycastTarget"));
            End(true);

            void Check(string label, bool present)
            {
                L("ui " + label + " present=" + present);
                Item("{\"check\":" + Esc(label) + ",\"present\":" + (present ? "true" : "false") + "}");
            }
        }

        static void GameSettingsWiring()
        {
            Begin("settings");
            const string path = "Assets/Rift/Scripts/Systems/GameSettings.cs";
            if (!File.Exists(path)) { End(true); return; }
            string source = File.ReadAllText(path);
            var members = new Regex(@"public static (?:readonly )?(?:int|float|bool|string) (\w+)", RegexOptions.Multiline)
                .Matches(source).Select(m => m.Groups[1].Value).Distinct().ToList();
            string allRuntime = string.Join("\n", ScriptFiles().Where(f => !f.EndsWith("GameSettings.cs"))
                .Select(File.ReadAllText));
            foreach (string member in members)
            {
                bool wiredOutside = Regex.IsMatch(allRuntime, @"\b" + Regex.Escape(member) + @"\b");
                bool wiredInside = Regex.Matches(source, @"\b" + Regex.Escape(member) + @"\b").Count > 1;
                L("setting " + member + " wiredOutside=" + wiredOutside + " usedInside=" + wiredInside);
                Item("{\"setting\":" + Esc(member) + ",\"wiredOutside\":" + (wiredOutside ? "true" : "false") +
                     ",\"usedInside\":" + (wiredInside ? "true" : "false") + "}");
            }
            End(true);
        }

        // ------------------------------------------------------- 1C: assets

        static void ModelMetadataAudit()
        {
            Begin("fbxMeta");
            string[] roots =
            {
                "Assets/Rift/Resources/Art/Models",
                "Assets/Rift/Resources/Art/ModelsRestyled"
            };
            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string meta in Directory.GetFiles(root, "*.fbx.meta", SearchOption.AllDirectories).OrderBy(f => f))
                {
                    string text = File.ReadAllText(meta);
                    string scale = Regex.Match(text, @"globalScale:\s*([0-9.eE+-]+)").Groups[1].Value;
                    string fileScale = Regex.Match(text, @"useFileScale:\s*(\d)").Groups[1].Value;
                    int loopOn = Regex.Matches(text, @"loopTime:\s*1").Count;
                    int loopOff = Regex.Matches(text, @"loopTime:\s*0").Count;
                    string fbx = meta.Substring(0, meta.Length - 5);
                    int clips = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<AnimationClip>()
                        .Count(c => !c.name.StartsWith("__preview__"));
                    L("fbx " + Path.GetFileNameWithoutExtension(fbx) + " globalScale=" + scale + " useFileScale=" + fileScale +
                      " clips=" + clips + " loopTime(on/off)=" + loopOn + "/" + loopOff);
                    Item("{\"fbx\":" + Esc(Relative(fbx)) + ",\"globalScale\":" + Esc(scale) +
                         ",\"useFileScale\":" + Esc(fileScale) + ",\"clips\":" + clips +
                         ",\"loopOn\":" + loopOn + ",\"loopOff\":" + loopOff + "}");
                }
            }
            End(true);
        }

        static void TextureFilterAudit()
        {
            Begin("textureFilter");
            string[] roots = { "Assets/Rift/Resources/Art/Textures", "Assets/Rift/Resources/Art/UI" };
            int nonPoint = 0;
            foreach (string root in roots)
            {
                if (!Directory.Exists(root)) continue;
                foreach (string meta in Directory.GetFiles(root, "*.png.meta", SearchOption.AllDirectories).OrderBy(f => f))
                {
                    string text = File.ReadAllText(meta);
                    Match filter = Regex.Match(text, @"filterMode:\s*(\d)");
                    if (!filter.Success || filter.Groups[1].Value == "0") continue;
                    nonPoint++;
                    Item("{\"texture\":" + Esc(Relative(meta.Substring(0, meta.Length - 5))) +
                         ",\"filterMode\":" + filter.Groups[1].Value + "}");
                }
            }
            End(true);
            L("textures not Point-filtered: " + nonPoint);
        }

        // -------------------------------------------------------- 1A: hot paths

        static readonly string[] HotPatterns =
        {
            @"FindObjectOfType", @"FindObjectsByType", @"FindFirstObjectByType", @"FindAnyObjectByType", @"GameObject\.Find",
            @"GetComponent<", @"Instantiate\(", @"\bDestroy\(", @"\.material\b", @"OverlapSphere", @"RaycastAll",
            @"\.Where\(", @"\.Select\(", @"\.ToList\(", @"\.OrderBy\(", @"\$""", @"string\.Format", @"\.ToString\(",
            @"Texture2D", @"new WaitForSeconds"
        };

        static void HotPathScan()
        {
            Begin("hotPaths");
            int hits = 0;
            foreach (string file in ScriptFiles())
            {
                string text = File.ReadAllText(file);
                foreach (string method in new[] { "Update", "FixedUpdate", "LateUpdate" })
                {
                    foreach (Match match in Regex.Matches(text, @"\b(?:void|IEnumerator)\s+" + method + @"\s*\([^)]*\)"))
                    {
                        int start = text.IndexOf('{', match.Index);
                        if (start < 0) continue;
                        int depth = 0, end = start;
                        for (int i = start; i < text.Length; i++)
                        {
                            if (text[i] == '{') depth++;
                            else if (text[i] == '}') { depth--; if (depth == 0) { end = i; break; } }
                        }
                        string body = text.Substring(start, Math.Min(end - start + 1, text.Length - start));
                        foreach (string pattern in HotPatterns)
                        {
                            foreach (Match hit in Regex.Matches(body, pattern))
                            {
                                string line = body.Substring(0, hit.Index).Split('\n').Last().Trim();
                                if (line.Length > 120) line = line.Substring(0, 120);
                                Item("{\"file\":" + Esc(Relative(file)) + ",\"line\":" + LineOf(text, start + hit.Index) +
                                     ",\"method\":" + Esc(method) + ",\"pattern\":" + Esc(pattern.Replace("\\", "")) +
                                     ",\"text\":" + Esc(line) + "}");
                                hits++;
                            }
                        }
                    }
                }
            }
            End(true);
            L("hot-path anti-pattern hits in Update/FixedUpdate/LateUpdate: " + hits);
        }

        // ------------------------------------------------------ 1A: invariants

        static void InvariantAudit()
        {
            Begin("invariants");
            const string directorPath = "Assets/Rift/Scripts/Gameplay/GameDirector.cs";
            string director = File.Exists(directorPath) ? File.ReadAllText(directorPath) : "";
            int rebuildStart = director.IndexOf("public void RebuildRunStats()", StringComparison.Ordinal);
            string rebuild = rebuildStart >= 0 ? director.Substring(rebuildStart, Math.Min(1800, director.Length - rebuildStart)) : "";
            Check("RebuildRunStats calls Player.RecomputeStats", rebuild.Contains("RecomputeStats"));
            Check("RebuildRunStats applies run layers (tomes + shrine picks)", rebuild.Contains("ApplyRunStatLayers"));
            Check("RebuildRunStats re-applies iconic passives", rebuild.Contains("IconicPassives.Apply"));
            Check("RebuildRunStats re-applies powerup overrides", rebuild.Contains("IsPowerupActive"));

            const string snapshotPath = "Assets/Rift/Scripts/Gameplay/StageSnapshot.cs";
            string snapshot = File.Exists(snapshotPath) ? File.ReadAllText(snapshotPath) : director;
            foreach (string field in new[] { "Level", "Gold", "CameraTargetPresent", "Weapons", "Tomes", "Items", "ShrineStatPicks" })
                Check("StageSnapshot carries " + field, snapshot.Contains(field));
            Check("StageSnapshot has Capture", snapshot.Contains("Capture("));
            Check("StageSnapshot has Matches", snapshot.Contains("Matches("));
            End(true);

            void Check(string label, bool ok)
            {
                L("invariant " + label + " = " + ok);
                Item("{\"check\":" + Esc(label) + ",\"ok\":" + (ok ? "true" : "false") + "}");
            }
        }
        // ===================================================== LIVE PLAY-MODE

        static readonly Stack<IEnumerator> Routine = new Stack<IEnumerator>();
        static float _waitUntil;
        static bool _finished;
        static bool _exitOnFinish = true;
        public static bool IsLiveAuditRunning => _hooked;

        public static void RunLiveAuditInEditor()
        {
            _exitOnFinish = false;
            RunLiveAudit();
        }
        static bool _exiting;
        static float _exitAt;
        static int _exitCode;
        static readonly List<string> LiveLines = new List<string>();
        static readonly List<string> ConsoleErrors = new List<string>();
        static readonly List<string> ConsoleWarnings = new List<string>();
        static bool _hooked;

        [MenuItem("Rift Survivors/Mega QA/Run Live Audit")]
        public static void RunLiveAudit()
        {
            Directory.CreateDirectory("Screenshots/mega_qa_after");
            LiveLines.Clear();
            ConsoleErrors.Clear();
            ConsoleWarnings.Clear();
            Routine.Clear();
            _finished = false;
            _exiting = false;
            _exitCode = 0;
            _waitUntil = 0f;

            EditorSceneManager.OpenScene("Assets/Scenes/RiftSurvivors.unity");
            // Disable domain reload so the update driver survives entering Play Mode.
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            if (!_hooked)
            {
                Application.logMessageReceived += OnLiveLog;
                EditorApplication.update += TickLive;
                _hooked = true;
            }
            Routine.Push(LiveRoutine());
            EditorApplication.isPlaying = true;
        }

        static void OnLiveLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Error || type == LogType.Assert || type == LogType.Exception)
                ConsoleErrors.Add("[" + type + "] " + condition + "\n" + stackTrace);
            else if (type == LogType.Warning)
                ConsoleWarnings.Add(condition);
        }

        static void TickLive()
        {
            if (_finished)
            {
                if (_exiting || EditorApplication.isPlaying) return;
                _exiting = true;
                _exitAt = Time.realtimeSinceStartup + 1f;
            }
            if (_exiting)
            {
                if (Time.realtimeSinceStartup < _exitAt) return;
                EditorSettings.enterPlayModeOptionsEnabled = false;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
                FinishLive();
                return;
            }
            if (!EditorApplication.isPlaying) return;
            if (Time.realtimeSinceStartup < _waitUntil) return;

            try
            {
                while (Routine.Count > 0)
                {
                    IEnumerator top = Routine.Peek();
                    if (!top.MoveNext())
                    {
                        Routine.Pop();
                        continue;
                    }
                    if (top.Current is IEnumerator nested) { Routine.Push(nested); continue; }
                    if (top.Current is MegaWait wait)
                    {
                        _waitUntil = Time.realtimeSinceStartup + wait.Seconds;
                        return;
                    }
                    return; // null or any other yield: one editor frame
                }
                FinishLive();
            }
            catch (Exception exception)
            {
                // One broken suite must not kill the remaining audit: drop it and resume
                // the parent routine on the next frame.
                Live("FAIL suite exception: " + exception.GetType().Name + ": " + exception.Message);
                if (Routine.Count > 0) Routine.Pop();
                if (Routine.Count == 0) FinishLive();
            }
        }

        static void FinishLive()
        {
            _finished = true;
            Time.timeScale = 1f;
            Live("CONSOLE errors=" + ConsoleErrors.Count + " warnings=" + ConsoleWarnings.Count);
            for (int i = 0; i < ConsoleErrors.Count; i++)
                Live("CONSOLE error[" + i + "] " + ConsoleErrors[i].Split('\n')[0]);
            for (int i = 0; i < ConsoleWarnings.Count; i++)
                Live("CONSOLE warn[" + i + "] " + ConsoleWarnings[i]);
            foreach (IGrouping<string, string> group in ConsoleWarnings
                         .GroupBy(w => w.Length > 70 ? w.Substring(0, 70) : w)
                         .OrderByDescending(g => g.Count()).Take(8))
                Live("CONSOLE warnGroup x" + group.Count() + " " + group.Key);
            Directory.CreateDirectory("Logs");
            File.WriteAllLines("Logs/mega_qa_live.log", LiveLines);
            Debug.Log("[MEGA-QA] live audit finished with " + LiveLines.Count + " lines -> Logs/mega_qa_live.log");
            if (_hooked)
            {
                Application.logMessageReceived -= OnLiveLog;
                EditorApplication.update -= TickLive;
                _hooked = false;
            }
            if (_exitOnFinish)
            {
                EditorApplication.Exit(_exitCode);
            }
            else
            {
                EditorSettings.enterPlayModeOptionsEnabled = false;
                EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.None;
                if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
                _exitOnFinish = true;
            }
        }

        static void Live(string message)
        {
            LiveLines.Add(message);
            Debug.Log("[MEGA-QA] " + message);
        }

        static void Check(string id, bool ok, string detail)
        {
            Live((ok ? "PASS " : "FAIL ") + id + (string.IsNullOrEmpty(detail) ? "" : " - " + detail));
        }

        static void Blocked(string id, string why) => Live("BLOCKED " + id + " - " + why);

        static IEnumerator Frames(int count)
        {
            for (int i = 0; i < count; i++) yield return null;
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            yield return new MegaWait(seconds);
        }

        static int CountType<T>() where T : Object => Object.FindObjectsByType<T>(FindObjectsSortMode.None).Length;

        static bool TrySetField(object target, string field, object value)
        {
            if (target == null) return false;
            FieldInfo info = target.GetType().GetField(field,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) return false;
            info.SetValue(target, value);
            return true;
        }

        static string Safe(Func<string> get)
        {
            try { return get(); }
            catch (Exception exception) { return "ERR(" + exception.GetType().Name + ": " + exception.Message + ")"; }
        }

        // Live drivers ------------------------------------------------------

        static IEnumerator LiveRoutine()
        {
            yield return Frames(4);
            GameDirector director = GameDirector.I;
            if (director == null)
            {
                Live("FATAL no GameDirector after scene boot");
                yield break;
            }
            Live("BOOT scene=RiftSurvivors director=" + director.name + " state=" + director.Current);
            yield return Suite1(director);
            yield return Suite2(director);
            yield return Suite3(director);
            yield return Suite4(director);
            yield return Suite5(director);
            yield return Suite6(director);
            yield return Suite7(director);
            yield return Suite8(director);
            yield return Suite9(director);
        }

        // ------------------------------------------------------------ Suite 1

        static IEnumerator Suite1(GameDirector director)
        {
            Camera camera = Camera.main;
            if (camera == null) { Live("S1 FAIL no main camera"); yield break; }
            UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp =
                UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline as UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset;
            Live("S1 screen=" + Screen.width + "x" + Screen.height +
                 " cameraRT=" + (camera.targetTexture != null ? camera.targetTexture.name : "null") +
                 " farClip=" + camera.farClipPlane);
            Live("S1 urpAsset=" + (urp != null ? urp.name : "null") +
                 " shadowDistance=" + QualitySettings.shadowDistance +
                 " cascades=" + Safe(() => urp.GetType().GetProperty("shadowCascadeCount")?.GetValue(urp)?.ToString() ?? "n/a") +
                 " mainLightShadows=" + Safe(() => urp.GetType().GetProperty("supportsMainLightShadows")?.GetValue(urp)?.ToString() ?? "n/a") +
                 " vSync=" + QualitySettings.vSyncCount + " targetFps=" + Application.targetFrameRate);
            Check("S1 nativeResolution", camera.targetTexture == null, "Camera.main.targetTexture must be null");
            yield return Capture("01_main_menu.png");
        }

        // ------------------------------------------------------------ Suite 2

        static IEnumerator Suite2(GameDirector director)
        {
            UnityEngine.EventSystems.EventSystem events = UnityEngine.EventSystems.EventSystem.current;
            var module = events != null ? events.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>() : null;
            int selectables = 0, withNavigation = 0;
            foreach (Selectable selectable in Object.FindObjectsByType<Selectable>(FindObjectsSortMode.None))
            {
                selectables++;
                if (selectable.navigation.mode != Navigation.Mode.None) withNavigation++;
            }
            int raycasters = Object.FindObjectsByType<GraphicRaycaster>(FindObjectsSortMode.None).Length;
            Live("S2 eventSystem=" + (events != null) +
                 " module=" + (module != null ? module.GetType().Name : "null") +
                 " actionsAssigned=" + (module != null && module.actionsAsset != null) +
                 " sendNavigationEvents=" + (events != null ? events.sendNavigationEvents.ToString() : "?") +
                 " graphicRaycasters=" + raycasters +
                 " selectables=" + selectables + " withKeyboardNavigation=" + withNavigation);

            Hud hud = HudInstance;
            MainMenuView mainMenu = Field<MainMenuView>(hud, "_mainMenu");
            GameObject menuCharacter = Field<GameObject>(director, "_menuCharacter");
            List<Text> options = Field<List<Text>>(mainMenu, "_options");
            int overlapping = 0;
            string warriorPoint = "no-warrior";
            if (menuCharacter != null && Camera.main != null)
            {
                Vector3 world = menuCharacter.transform.position + Vector3.up * 1f;
                Vector3 screen = Camera.main.WorldToScreenPoint(world);
                warriorPoint = screen.ToString("F0");
                foreach (Text option in options)
                {
                    if (option == null || !option.gameObject.activeInHierarchy) continue;
                    var rect = (RectTransform)option.transform.parent;
                    if (RectTransformUtility.RectangleContainsScreenPoint(rect, screen, null)) overlapping++;
                }
            }
            Live("S2 warriorScreenPoint=" + warriorPoint + " menuButtonsOverlappingWarrior=" + overlapping + "/" + options.Count);
            Check("S2 turntableUnobstructed", overlapping == 0, overlapping + " buttons overlap the warrior");

            InvokePrivate(director, "ShowMenuScreen", UiScreen.Characters);
            yield return Frames(4);
            CharacterSelectView characters = Field<CharacterSelectView>(hud, "_characters");
            List<Text> rows = Field<List<Text>>(characters, "_rows");
            Transform rowsRoot = Field<Transform>(characters, "_rowsRoot");
            int emptyRows = 0, zeroCards = 0, outsidePanel = 0;
            foreach (Text row in rows)
            {
                if (row == null) { emptyRows++; continue; }
                if (string.IsNullOrEmpty(row.text)) emptyRows++;
                var rect = (RectTransform)row.transform;
                if (rect.rect.height < 0.5f || rect.rect.width < 0.5f) zeroCards++;
                if (rowsRoot != null && !rect.IsChildOf(rowsRoot)) outsidePanel++;
            }
            Live("S2 charSelect roster=" + CharacterDatabase.All.Count + " rows=" + rows.Count +
                 " emptyRows=" + emptyRows + " zeroPxCards=" + zeroCards + " rowsOutsidePanel=" + outsidePanel);
            yield return Capture("02_char_select_class1.png");

            string beforeMesh = TurntableMesh(director);
            InvokePrivate(director, "OnCharacterRowClicked", 1);
            yield return Frames(4);
            int characterIndex = Field<int>(director, "_characterIndex");
            string afterMesh = TurntableMesh(director);
            Live("S2 classClick index=" + characterIndex +
                 " id=" + Safe(() => CharacterDatabase.All[characterIndex].Id) +
                 " before=" + beforeMesh + " after=" + afterMesh +
                 " modelSwapped=" + (beforeMesh != afterMesh));
            yield return Capture("03_char_select_class2.png");
        }

        static string TurntableMesh(GameDirector director)
        {
            GameObject menuCharacter = Field<GameObject>(director, "_menuCharacter");
            if (menuCharacter == null) return "none";
            foreach (SkinnedMeshRenderer skinned in menuCharacter.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skinned.sharedMesh != null) return skinned.sharedMesh.name + " v=" + skinned.sharedMesh.vertexCount;
            foreach (MeshFilter filter in menuCharacter.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null) return filter.sharedMesh.name + " v=" + filter.sharedMesh.vertexCount;
            return "primitive";
        }

        // ------------------------------------------------------------ Suite 3

        static IEnumerator Suite3(GameDirector director)
        {
            Hud hud = HudInstance;
            InvokePrivate(director, "ShowMenuScreen", UiScreen.Settings);
            yield return Frames(4);
            SettingsView settings = Field<SettingsView>(hud, "_settings");
            GameObject root = Field<GameObject>(settings, "_root");
            Live("S3 tabs=" + settings.TabCount + " names=" + string.Join(",", SettingsView.TabNames));

            var problems = new List<string>();
            for (int t = 0; t < settings.TabCount; t++)
            {
                settings.SelectTab(t);
                yield return Frames(2);
                int rowCount = settings.CurrentTabRowCount;
                for (int r = 0; r < rowCount; r++)
                {
                    settings.ClickRow(r);
                    yield return null;
                    ScanSettingsTexts(root, "tab" + t + "_row" + r, problems);
                }
                if (t == 0) yield return Capture("04_settings_gameplay_clicked.png");
                if (t == 1) yield return Capture("05_settings_video_audio_controls.png");
            }
            Live("S3 disappearingText=" + (problems.Count == 0 ? "none" : string.Join(" | ", problems.Take(12))) +
                 " problemCount=" + problems.Count);
            Check("S3 noDisappearingText", problems.Count == 0, problems.Count + " flagged labels");

            // Test persistence + Fullscreen wiring + RESET DEFAULTS.
            GameSettings.Master = 0.123f;
            GameSettings.DisplayMode = 0;
            GameSettings.Save();
            GameSettings.Master = 1f;
            GameSettings.DisplayMode = 2;
            GameSettings.Load();
            bool persisted = Mathf.Abs(GameSettings.Master - 0.123f) < 0.001f && GameSettings.Fullscreen;
            Check("S3 persistenceAndFullscreen", persisted, "master=" + GameSettings.Master.ToString("F3") + " fs=" + GameSettings.Fullscreen);

            settings.ClickResetDefaults();
            yield return Frames(2);
            bool resetOk = Mathf.Abs(GameSettings.Master - 1f) < 0.001f && GameSettings.DisplayMode == 2 && !GameSettings.Fullscreen;
            Check("S3 resetDefaults", resetOk, "master=" + GameSettings.Master.ToString("F2") + " mode=" + GameSettings.DisplayModeLabel);
        }

        static void ScanSettingsTexts(GameObject root, string step, List<string> problems)
        {
            if (root == null) return;
            foreach (Text text in root.GetComponentsInChildren<Text>(true))
            {
                if (!text.gameObject.activeInHierarchy) continue;
                if (text.color.a < 0.5f) problems.Add(step + ":" + text.name + " alpha=" + text.color.a.ToString("F2"));
                Rect rect = ((RectTransform)text.transform).rect;
                if (rect.width < 1f || rect.height < 1f)
                    problems.Add(step + ":" + text.name + " rect=" + rect.width.ToString("F0") + "x" + rect.height.ToString("F0"));
            }
        }

        // ------------------------------------------------------------ Suite 4

        static IEnumerator Suite4(GameDirector director)
        {
            InvokePrivate(director, "ShowMenuScreen", UiScreen.Quests);
            yield return Frames(4);
            int scrollRects = Object.FindObjectsByType<ScrollRect>(FindObjectsSortMode.None).Length;
            int masks = Object.FindObjectsByType<RectMask2D>(FindObjectsSortMode.None).Length;
            Live("S4 quests catalog=" + CountStaticList("QuestCatalog", "All") +
                 " scrollRects=" + scrollRects + " rectMask2D=" + masks);
            yield return Capture("06_quests_unlocks.png");

            InvokePrivate(director, "ShowMenuScreen", UiScreen.Unlocks);
            yield return Frames(4);
            object meta = Field<object>(director, "_meta");
            int catalog = -1;
            MethodInfo catalogMethod = typeof(UnlocksShopView).GetMethod("Catalog", BindingFlags.Public | BindingFlags.Static);
            if (catalogMethod?.Invoke(null, new[] { meta }) is ICollection entries) catalog = entries.Count;
            object data = Field<object>(meta, "Data");
            int silver = data != null ? Convert.ToInt32(Field<object>(data, "Silver")) : -1;
            InvokePrivate(director, "OnUnlockRowClicked", 0);
            yield return null;
            int silverAfter = data != null ? Convert.ToInt32(Field<object>(data, "Silver")) : -1;
            Live("S4 unlocks catalog=" + catalog + " silver=" + silver + " afterClick0=" + silverAfter +
                 " gold=" + director.Gold);

            InvokePrivate(director, "ShowMenuScreen", UiScreen.Main);
            yield return null;
            Live("S4 unwind menuScreen=" + Field<UiScreen>(director, "_menuScreen") +
                 " timeScale=" + Time.timeScale + " cursor=" + Cursor.lockState +
                 " offersPresent=" + (Field<object>(HudInstance, "_offers") != null));
        }

        // ------------------------------------------------------------ capture

        static IEnumerator Capture(string fileName)
        {
            Camera camera = Camera.main;
            if (camera == null) { Live("CAPTURE " + fileName + " FAILED no camera"); yield break; }
            Canvas[] canvases = Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
            var modes = new RenderMode[canvases.Length];
            var cams = new Camera[canvases.Length];
            var planes = new float[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                modes[i] = canvases[i].renderMode;
                cams[i] = canvases[i].worldCamera;
                planes[i] = canvases[i].planeDistance;
                if (canvases[i].renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvases[i].renderMode = RenderMode.ScreenSpaceCamera;
                    canvases[i].worldCamera = camera;
                    canvases[i].planeDistance = 1f;
                }
            }
            Canvas.ForceUpdateCanvases();
            const int width = 1920, height = 1080;
            var target = new RenderTexture(width, height, 24);
            RenderTexture previous = camera.targetTexture;
            yield return null;
            camera.targetTexture = target;
            yield return null;
            yield return null;
            camera.targetTexture = previous;
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                canvases[i].renderMode = modes[i];
                canvases[i].worldCamera = cams[i];
                canvases[i].planeDistance = planes[i];
            }

            string path = "Screenshots/mega_qa_after/" + fileName;
            RenderTexture active = RenderTexture.active;
            RenderTexture.active = target;
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            int lit = 0;
            try
            {
                texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
                Color32[] pixels = texture.GetPixels32();
                for (int i = 0; i < pixels.Length; i += 97)
                    if (pixels[i].r + pixels[i].g + pixels[i].b > 12) lit++;
            }
            finally
            {
                RenderTexture.active = active;
                Object.Destroy(texture);
                Object.Destroy(target);
            }
            long bytes = File.Exists(path) ? new FileInfo(path).Length : 0;
            Live("CAPTURE " + fileName + " " + width + "x" + height + " bytes=" + bytes + " lit=" + lit +
                 " => " + (bytes > 1000 && lit > 0 ? "OK" : "SUSPICIOUS"));
        }

        static void FrameCamera(Vector3 target, Vector3 offset)
        {
            Camera camera = Camera.main;
            if (camera == null) return;
            var thirdPerson = camera.GetComponent<ThirdPersonCamera>();
            if (thirdPerson != null) thirdPerson.enabled = false;
            camera.transform.position = target + offset;
            camera.transform.LookAt(target);
        }

        static void FollowPlayer(GameDirector director)
        {
            Camera camera = Camera.main;
            if (camera == null || director.Player == null) return;
            var thirdPerson = camera.GetComponent<ThirdPersonCamera>();
            if (thirdPerson == null) return;
            thirdPerson.Target = director.Player;
            thirdPerson.enabled = true;
        }

        // ------------------------------------------------------------ Suite 5

        static void AuditEntity(string kind, GameObject go, bool gameplayEntity)
        {
            if (go == null) return;
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            Bounds bounds = default;
            bool has = false;
            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled) continue;
                if (!has) { bounds = renderer.bounds; has = true; }
                else bounds.Encapsulate(renderer.bounds);
            }
            if (!has) return;

            int verts = 0;
            foreach (SkinnedMeshRenderer skinned in go.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (skinned.sharedMesh != null) verts += skinned.sharedMesh.vertexCount;
            foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>(true))
                if (filter.sharedMesh != null) verts += filter.sharedMesh.vertexCount;

            var shaders = new SortedSet<string>();
            int pink = 0;
            foreach (Renderer renderer in renderers)
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material == null || material.shader == null) continue;
                    shaders.Add(material.shader.name);
                    if (material.shader.name == "Hidden/InternalErrorShader") pink++;
                }

            float ground = TerrainField.SampleHeight(bounds.center.x, bounds.center.z);
            float clearance = bounds.min.y - ground;
            bool badHeight = gameplayEntity && (bounds.size.y > 6f || bounds.size.y < 0.3f);
            bool floating = Mathf.Abs(clearance) > 0.25f;
            Live("S5 " + kind + " name=" + go.name +
                 " verts=" + verts +
                 " height=" + bounds.size.y.ToString("F2") +
                 " clearance=" + clearance.ToString("F2") +
                 " shaders=[" + string.Join(",", shaders) + "]" +
                 (pink > 0 ? " PINK=" + pink : "") +
                 (badHeight ? " HEIGHT-FAIL" : "") +
                 (floating ? " FLOAT-FLAG" : ""));
        }

        static IEnumerator MeasureBoneDelta(GameObject root, string label, float seconds)
        {
            SkinnedMeshRenderer skinned = null;
            foreach (SkinnedMeshRenderer renderer in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (renderer.bones != null && renderer.bones.Length > 0) { skinned = renderer; break; }
            if (skinned == null) { Blocked("S5 bones-" + label, "no skinned bones (static mesh)"); yield break; }

            Transform[] bones = skinned.bones;
            Transform[] sample = new Transform[Mathf.Min(bones.Length, 64)];
            for (int i = 0; i < sample.Length; i++) sample[i] = bones[i * bones.Length / sample.Length];
            Animator animator = skinned.GetComponentInParent<Animator>();
            string controller = animator != null && animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.name : "none";
            var positions = new Vector3[sample.Length];
            var rotations = new Quaternion[sample.Length];
            for (int i = 0; i < sample.Length; i++) { positions[i] = sample[i].localPosition; rotations[i] = sample[i].localRotation; }
            yield return new MegaWait(seconds);
            float positionDelta = 0f, angleDelta = 0f;
            for (int i = 0; i < sample.Length; i++)
            {
                if (sample[i] == null) continue;
                positionDelta = Mathf.Max(positionDelta, Vector3.Distance(positions[i], sample[i].localPosition));
                angleDelta = Mathf.Max(angleDelta, Quaternion.Angle(rotations[i], sample[i].localRotation));
            }
            Live("S5 bones-" + label + " animator=" + controller + " sampled=" + sample.Length + "/" + bones.Length +
                 " deltaPos=" + positionDelta.ToString("F4") + " deltaAngle=" + angleDelta.ToString("F2") + "deg/" + seconds + "s");
        }

        static IEnumerator Suite5(GameDirector director)
        {
            InvokePrivate(director, "StartRun");
            yield return Frames(30);
            PlayerController player = director.Player;
            if (player == null) { Live("S5 FAIL no player after StartRun"); yield break; }
            Live("S5 run state=" + director.Current + " player=" + player.name + " enemies=" + CountType<Enemy>() +
                 " shops=" + CountType<ShopNpc>() + " chargeShrines=" + CountType<ChargeShrine>() +
                 " greedShrines=" + CountType<GreedShrine>() + " chests=" + CountType<Chest>() +
                 " pots=" + CountType<BreakablePot>() + " portals=" + CountType<BossPortal>());

            AuditEntity("player", player.gameObject, true);
            foreach (ShopNpc shop in Object.FindObjectsByType<ShopNpc>(FindObjectsSortMode.None))
                AuditEntity("shopNpc:" + shop.ShopId, shop.gameObject, true);
            foreach (ChargeShrine shrine in Object.FindObjectsByType<ChargeShrine>(FindObjectsSortMode.None))
                AuditEntity("chargeShrine", shrine.gameObject, true);
            foreach (GreedShrine shrine in Object.FindObjectsByType<GreedShrine>(FindObjectsSortMode.None))
                AuditEntity("greedShrine", shrine.gameObject, true);
            int chests = 0;
            foreach (Chest chest in Object.FindObjectsByType<Chest>(FindObjectsSortMode.None))
                if (chests++ < 2) AuditEntity("chest", chest.gameObject, true);
            int pots = 0;
            foreach (BreakablePot pot in Object.FindObjectsByType<BreakablePot>(FindObjectsSortMode.None))
                if (pots++ < 2) AuditEntity("pot", pot.gameObject, true);
            foreach (BossPortal portal in Object.FindObjectsByType<BossPortal>(FindObjectsSortMode.None))
                AuditEntity("bossPortal", portal.gameObject, true);
            int enemies = 0;
            foreach (Enemy enemy in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
                if (enemies++ < 8) AuditEntity("enemy:" + enemy.name, enemy.gameObject, true);

            yield return MeasureBoneDelta(player.gameObject, "playerIdle", 0.4f);
            foreach (ShopNpc shop in Object.FindObjectsByType<ShopNpc>(FindObjectsSortMode.None))
                yield return MeasureBoneDelta(shop.gameObject, "shop-" + shop.ShopId, 0.4f);

            Rigidbody body = player.GetComponent<Rigidbody>();
            if (body != null) body.linearVelocity = player.transform.forward * player.Stats.MoveSpeed;
            yield return MeasureBoneDelta(player.gameObject, "playerMoving", 0.4f);

            yield return Frames(20);
            yield return Capture("09_gameplay_hud_and_scale.png");

            ShopNpc nearestShop = Object.FindFirstObjectByType<ShopNpc>();
            if (nearestShop != null)
            {
                FrameCamera(nearestShop.transform.position + Vector3.up * 1.2f, new Vector3(0f, 2.6f, -5.2f));
                yield return Frames(2);
                yield return Capture("10_npc_shrine_pot_closeup.png");
            }
            FollowPlayer(director);
        }

        // ------------------------------------------------------------ Suite 6

        sealed class MapFingerprint
        {
            public int Seed;
            public ulong Hash;
            public string Pois;
            public override string ToString() => "seed=" + Seed + " hash=" + Hash.ToString("X16");
        }

        static MapFingerprint Fingerprint()
        {
            GenerativeMapBuilder builder = TerrainField.Current;
            var pois = new StringBuilder();
            for (int i = 0; i < builder.Pois.Count; i++)
            {
                if (i > 0) pois.Append(';');
                pois.Append(builder.Pois[i].Name).Append('@')
                    .Append(builder.Pois[i].Position.x.ToString("F1")).Append(',')
                    .Append(builder.Pois[i].Position.y.ToString("F1"));
            }
            const ulong offset = 1469598103934665603UL;
            const ulong prime = 1099511628211UL;
            ulong hash = offset;
            float half = builder.WorldSize * 0.5f;
            for (int i = 0; i < 40; i++)
                for (int j = 0; j < 40; j++)
                {
                    hash ^= (ulong)(long)Math.Round(builder.SampleHeight(-half + 2f * half * i / 39f, -half + 2f * half * j / 39f) * 1000.0);
                    hash *= prime;
                }
            return new MapFingerprint { Seed = TerrainField.CurrentSeed, Hash = hash, Pois = pois.ToString() };
        }

        static IEnumerator Suite6(GameDirector director)
        {
            FrameCamera(Vector3.up * 12f, new Vector3(0f, 150f, -190f));
            yield return Frames(2);
            yield return Capture("07_world_vista_run1.png");
            MapFingerprint run1 = Fingerprint();
            Live("S6 run1 " + run1 + " worldSize=" + TerrainField.WorldSize + " pois=" + run1.Pois);

            InvokePrivate(director, "StartRun");
            yield return Frames(15);
            FrameCamera(Vector3.up * 12f, new Vector3(0f, 150f, -190f));
            yield return Frames(2);
            yield return Capture("08_world_vista_run2.png");
            MapFingerprint run2 = Fingerprint();
            Live("S6 run2 " + run2 + " pois=" + run2.Pois);
            Check("S6 seedsDistinct", run1.Seed != run2.Seed, run1.Seed + " vs " + run2.Seed);
            Check("S6 poiLayoutsDistinct", run1.Pois != run2.Pois, "POI strings differ");
            Check("S6 heightfieldDistinct", run1.Hash != run2.Hash, run1.Hash.ToString("X16") + " vs " + run2.Hash.ToString("X16"));

            TerrainField.Rebuild(run1.Seed);
            MapFingerprint repeat = Fingerprint();
            Check("S6 sameSeedReproducible", repeat.Hash == run1.Hash, "rebuilt seed " + run1.Seed + " -> " + repeat.Hash.ToString("X16"));

            Live("S6 counts shops=" + CountType<ShopNpc>() + " charge=" + CountType<ChargeShrine>() +
                 " greed=" + CountType<GreedShrine>() + " chests=" + CountType<Chest>() +
                 " pots=" + CountType<BreakablePot>() + " portal=" + CountType<BossPortal>());

            // Height accuracy: analytic field vs physics collider.
            var random = new System.Random(1234);
            float half = TerrainField.WorldSize * 0.5f - 8f;
            int samples = 0;
            double sum = 0, max = 0;
            Vector3 worst = Vector3.zero;
            for (int i = 0; i < 150; i++)
            {
                float x = (float)(random.NextDouble() * 2 - 1) * half;
                float z = (float)(random.NextDouble() * 2 - 1) * half;
                float expected = TerrainField.SampleHeight(x, z);
                if (!Physics.Raycast(new Vector3(x, 260f, z), Vector3.down, out RaycastHit hit, 420f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                double error = Math.Abs(hit.point.y - expected);
                sum += error;
                if (error > max) { max = error; worst = new Vector3(x, hit.point.y, z); }
                samples++;
            }
            Live("S6 heightAccuracy samples=" + samples + "/150 meanError=" + (sum / Math.Max(1, samples)).ToString("F3") +
                 " maxError=" + max.ToString("F3") + " worstAt=" + worst.ToString("F1"));
            Check("S6 heightErrorUnderOne", max < 1f, max.ToString("F3") + "u max");

            // Live climb: re-enable ThirdPersonCamera after vista shots, find a ramp with real uphill height, drive uphill.
            FollowPlayer(director);
            PlayerController player = director.Player;
            Rigidbody rigidbody = player != null ? player.GetComponent<Rigidbody>() : null;
            Vector3 climbStart = Vector3.zero;
            Vector3 climbNormal = Vector3.up;
            float slope = 0;
            bool found = false;
            for (int attempt = 0; attempt < 800 && !found; attempt++)
            {
                float x = (float)(random.NextDouble() * 2 - 1) * 60f;
                float z = (float)(random.NextDouble() * 2 - 1) * 60f;
                if (!Physics.Raycast(new Vector3(x, 260f, z), Vector3.down, out RaycastHit hit, 420f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                float angle = Vector3.Angle(hit.normal, Vector3.up);
                if (angle <= 8f || angle >= 30f) continue;
                Vector3 up = new Vector3(-hit.normal.x, 0f, -hit.normal.z).normalized;
                if (TerrainField.SampleHeight(x + up.x * 12f, z + up.z * 12f) - hit.point.y < 2.5f) continue;
                climbStart = hit.point + Vector3.up * 1.2f;
                climbNormal = hit.normal;
                slope = angle;
                found = true;
            }
            if (found && player != null && rigidbody != null)
            {
                player.transform.position = climbStart;
                rigidbody.position = climbStart;
                rigidbody.linearVelocity = Vector3.zero;
                Physics.SyncTransforms();
                yield return Frames(10);
                float startY = player.transform.position.y;
                Vector3 uphill = new Vector3(-climbNormal.x, 0f, -climbNormal.z).normalized;
                Camera mainCam = Camera.main;
                var thirdPerson = mainCam != null ? mainCam.GetComponent<ThirdPersonCamera>() : null;
                float uphillYaw = Mathf.Atan2(uphill.x, uphill.z) * Mathf.Rad2Deg;
                if (thirdPerson != null) { thirdPerson.Yaw = uphillYaw; thirdPerson.Pitch = 15f; }
                float climbUntil = Time.realtimeSinceStartup + 2.5f;
                while (Time.realtimeSinceStartup < climbUntil)
                {
                    if (thirdPerson != null) thirdPerson.Yaw = uphillYaw;
                    player.SetSimulatedInput(new Vector2(0f, 1f), 0f, false, false);
                    yield return null;
                }
                player.ClearSimulatedInput();
                float endY = player.transform.position.y;
                Live("S6 climb startY=" + startY.ToString("F2") + " endY=" + endY.ToString("F2") +
                     " deltaY=" + (endY - startY).ToString("F2") + " slope=" + slope.ToString("F1") +
                     " snagged=" + (endY - startY < 0.2f));
                Check("S6 climbMakesProgress", endY - startY >= 1.5f, (endY - startY).ToString("F2") + "u gained");
            }
            else Blocked("S6 climb", "no physics slope 8-30deg found or no rigidbody");

            // Enemy leash: teleport far and confirm enemies are around the player.
            if (player != null)
            {
                player.transform.position = new Vector3(150f, TerrainField.SampleHeight(150f, 150f) + 2f, 150f);
                yield return Frames(180);
                float nearest = float.MaxValue;
                foreach (Enemy enemy in Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None))
                    nearest = Mathf.Min(nearest, Vector3.Distance(enemy.transform.position, player.transform.position));
                Live("S6 leash enemies=" + CountType<Enemy>() + " nearest=" + nearest.ToString("F1") + "u");
                Check("S6 leashKeepsEnemiesNear", CountType<Enemy>() == 0 || nearest < 120f, nearest.ToString("F1") + "u");
            }
            FollowPlayer(director);
        }

        // ------------------------------------------------------------ Suite 7

        static IEnumerator Suite7(GameDirector director)
        {
            if (director.Current != GameDirector.State.Playing)
            {
                InvokePrivate(director, "StartRun");
                yield return Frames(10);
            }
            PlayerController player = director.Player;
            if (player == null) { Live("S7 FAIL no player"); yield break; }
            player.SetInvulnerable(600f);
            Rigidbody body = player.GetComponent<Rigidbody>();
            float baseWalk = player.Stats.MoveSpeed;

            // Straight single jump on the flat spawn pad.
            player.transform.position = TerrainField.Snap(Vector3.zero) + Vector3.up * 1.2f;
            if (body != null) body.linearVelocity = Vector3.zero;
            yield return Frames(20);
            if (body != null) body.linearVelocity = Vector3.forward * baseWalk;
            InvokePrivate(player, "Jump");
            Vector3 start = player.transform.position;
            float peak = 0f, airTime = 0f;
            while (airTime < 4f && (airTime < 0.15f || !player.IsGrounded))
            {
                airTime += Time.deltaTime;
                if (body != null) peak = Mathf.Max(peak, new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude);
                yield return null;
            }
            float arc = Vector3.ProjectOnPlane(player.transform.position - start, Vector3.up).magnitude;
            Live("S7 StraightSingleJump baseWalk=" + baseWalk.ToString("F2") + " peakHoriz=" + peak.ToString("F2") +
                 " arc=" + arc.ToString("F2") + "u airTime=" + airTime.ToString("F2") +
                 " speedRatio=" + (peak / baseWalk).ToString("F2"));
            Check("S7 singleJumpArc<9.5u", arc < 9.5f, arc.ToString("F2") + "u");
            Check("S7 singleJumpPeak<1.15x", peak < baseWalk * 1.15f + 0.01f, (peak / baseWalk).ToString("F2") + "x");

            // Megabonk strafe chain driven by PlayerController.SetSimulatedInput.
            player.transform.position = TerrainField.Snap(Vector3.zero) + Vector3.up * 1.2f;
            if (body != null) body.linearVelocity = Vector3.zero;
            yield return Frames(15);
            Camera strafeCam = Camera.main;
            var strafeTp = strafeCam != null ? strafeCam.GetComponent<ThirdPersonCamera>() : null;
            if (strafeTp != null) { strafeTp.Yaw = 0f; strafeTp.Pitch = 15f; }
            if (body != null) body.linearVelocity = Vector3.forward * baseWalk;
            float[] hopSpeeds = new float[6];
            for (int hop = 0; hop < 6; hop++)
            {
                player.SetSimulatedInput(new Vector2(1f, 1f), 0f, true, false);
                yield return null;
                float hopAir = 0f;
                float hopPeak = 0f;
                while (hopAir < 1.2f && (hopAir < 0.12f || !player.IsGrounded))
                {
                    hopAir += Time.deltaTime;
                    player.SetSimulatedInput(new Vector2(1f, 1f), 60f * Time.deltaTime, false, false);
                    if (body != null)
                        hopPeak = Mathf.Max(hopPeak, new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude);
                    yield return null;
                }
                hopSpeeds[hop] = hopPeak;
            }
            player.ClearSimulatedInput();
            Live("S7 MegabonkStrafeChain baseWalk=" + baseWalk.ToString("F2") +
                 " hop1=" + hopSpeeds[0].ToString("F2") +
                 " hop2=" + hopSpeeds[1].ToString("F2") +
                 " hop4=" + hopSpeeds[3].ToString("F2") +
                 " hop6=" + hopSpeeds[5].ToString("F2") +
                 " maxRatio=" + (hopSpeeds.Max() / baseWalk).ToString("F2") + "x");
            Check("S7 MegabonkStrafeChain", hopSpeeds.Max() > baseWalk * 1.15f,
                "max " + (hopSpeeds.Max() / baseWalk).ToString("F2") + "x");
            Live("S7 hopMultiplier=" + player.HopSpeedMultiplier.ToString("F2") + " chainCount=" + player.BhopChainCount);
            // Slide safety net: crouch-slide vs standing after the same 0.25s.
            player.transform.position = TerrainField.Snap(Vector3.zero) + Vector3.up * 1.2f;
            yield return Frames(10);
            if (body != null) body.linearVelocity = new Vector3(baseWalk * 1.8f, 0f, 0f);
            player.SetSimulatedInput(Vector2.zero, 0f, false, true);
            yield return new MegaWait(0.25f);
            float slideRetained = body != null ? new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude / baseWalk : -1f;
            player.ClearSimulatedInput();
            yield return Frames(10);
            if (body != null) body.linearVelocity = new Vector3(baseWalk * 1.8f, 0f, 0f);
            yield return new MegaWait(0.25f);
            float standRetained = body != null ? new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude / baseWalk : -1f;
            Live("S7 CrouchSlideSafetyNet slideRetained=" + slideRetained.ToString("F2") + "x standing=" +
                 standRetained.ToString("F2") + "x");
            Check("S7 slideRetainsMoreThanStanding", slideRetained >= standRetained - 0.01f,
                 slideRetained.ToString("F2") + " vs " + standRetained.ToString("F2"));

            // Downhill slide-hop from the real downhill branch.
            Vector3 downhill = Vector3.zero;
            Vector3 downhillNormal = Vector3.up;
            bool foundDownhill = false;
            for (int attempt = 0; attempt < 1200 && !foundDownhill; attempt++)
            {
                float x = (float)(new System.Random(attempt).NextDouble() * 2 - 1) * 90f;
                float z = (float)(new System.Random(attempt + 991).NextDouble() * 2 - 1) * 90f;
                Vector3 n = TerrainField.SampleNormal(x, z);
                float angle = Vector3.Angle(n, Vector3.up);
                if (angle >= 12f && angle <= 28f)
                {
                    downhill = new Vector3(x, TerrainField.SampleHeight(x, z) + 1.1f, z);
                    downhillNormal = n;
                    foundDownhill = true;
                }
            }
            if (foundDownhill && body != null)
            {
                player.transform.position = downhill;
                body.linearVelocity = Vector3.zero;
                yield return Frames(10);
                Vector3 downDir = Vector3.ProjectOnPlane(Vector3.down, downhillNormal).normalized;
                body.linearVelocity = downDir * (baseWalk * 0.85f);
                float preSlide = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude;
                player.SetSimulatedInput(Vector2.zero, 0f, false, true);
                yield return new MegaWait(0.45f);
                float bottom = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude;
                TrySetField(player, "_landingGrace", 0.15f);
                InvokePrivate(player, "Jump");
                float postJump = new Vector3(body.linearVelocity.x, 0f, body.linearVelocity.z).magnitude;
                player.ClearSimulatedInput();
                object gameHud = Field<object>(HudInstance, "_gameHud");
                Text speedText = Field<Text>(gameHud, "_speed");
                Live("S7 DownhillSlideHop preSlide=" + preSlide.ToString("F2") + " bottom=" + bottom.ToString("F2") +
                     " postJump=" + postJump.ToString("F2") + " hud=" + (speedText != null ? speedText.text : "-") +
                     " hudColor=" + (speedText != null ? speedText.color.ToString() : "-"));
                Check("S7 downhillSlideAccelerates", bottom > preSlide,
                    preSlide.ToString("F2") + " -> " + bottom.ToString("F2"));
            }
            else Blocked("S7 downhillSlideHop", "no downhill found or no rigidbody");
        }

        // ------------------------------------------------------------ Suite 8

        static IEnumerator Suite8(GameDirector director)
        {
            SetField(director, "_tier", 2); // two stages so the next-stage portal really advances
            InvokePrivate(director, "StartRun");
            yield return Frames(15);
            PlayerController player = director.Player;
            if (player == null) { Live("S8 FAIL no player"); yield break; }
            player.SetInvulnerable(600f);
            player.Stats.XpGain = 0f;

            // Opening pacing at t=10s (fast-forwarded 3x to keep the audit short).
            Time.timeScale = 3f;
            object wave = Field<object>(director, "_wave");
            Type waveType = wave.GetType();
            float guard = 0f;
            while ((float)waveType.GetProperty("Elapsed").GetValue(wave) < 10f && guard < 20f)
            {
                guard += Time.unscaledDeltaTime;
                yield return null;
            }
            Time.timeScale = 1f;
            Live("S8 pacing t=" + ((float)waveType.GetProperty("Elapsed").GetValue(wave)).ToString("F2") +
                 " interval=" + ((float)waveType.GetProperty("SpawnInterval").GetValue(wave)).ToString("F3") +
                 " speedScale=" + ((float)waveType.GetProperty("SpeedScale").GetValue(wave)).ToString("F3") +
                 " enemies=" + CountType<Enemy>() +
                 " eliteChance=" + ((float)waveType.GetProperty("EliteChance").GetValue(wave)).ToString("F3") +
                 " playerWalk=" + player.Stats.MoveSpeed.ToString("F2"));
            player.Stats.XpGain = 1f;

            // Combat loop: auto weapon kills, damage numbers, XP orbs.
            int killsBefore = Field<int>(director, "_kills");
            for (int i = 0; i < 6; i++) InvokePrivateResult(director, "SpawnEnemyAt", EnemyKind.Chaser, player.transform.position + player.transform.forward * 5f + new Vector3((i - 3) * 1.5f, 0f, i % 3));
            yield return new MegaWait(3f);
            int killsAfter = Field<int>(director, "_kills");
            object damageNumbers = Field<object>(director, "_damageNumbers");
            int activeNumbers = damageNumbers != null && Field<object>(damageNumbers, "_active") is ICollection numbers ? numbers.Count : -1;
            int orbs = Field<object>(director, "_orbs") is ICollection orbList ? orbList.Count : -1;
            Live("S8 combat kills=" + killsBefore + "->" + killsAfter + " enemies=" + CountType<Enemy>() +
                 " activeDamageNumbers=" + activeNumbers + " xpOrbs=" + orbs);
            Check("S8 autoWeaponsKill", killsAfter > killsBefore, "+" + (killsAfter - killsBefore) + " kills");

            // Drain any incidental level-up triggered by combat XP orbs so world interactables run in Playing state.
            int preDrain = 0;
            while (director.Current == GameDirector.State.LevelUp && preDrain++ < 10)
            {
                InvokePrivate(director, "ChooseOffer", 0);
                yield return Frames(2);
            }

            // Charge shrine: stand inside and let it charge.
            ChargeShrine chargeShrine = Object.FindFirstObjectByType<ChargeShrine>();
            if (chargeShrine != null)
            {
                Vector3 shrineSpot = chargeShrine.transform.position + new Vector3(1.2f, 1.2f, 0f);
                player.transform.position = shrineSpot;
                Rigidbody prb = player.GetComponent<Rigidbody>();
                if (prb != null) { prb.position = shrineSpot; prb.linearVelocity = Vector3.zero; }
                Physics.SyncTransforms();
                yield return new MegaWait(ChargeShrine.ChargeSeconds + 0.5f);
                Live("S8 chargeShrine progress=" + chargeShrine.ChargeProgress.ToString("F2") +
                     " consumed=" + chargeShrine.Consumed);
                Check("S8 chargeShrineCharged", chargeShrine.ChargeProgress > 0f, "progress " + chargeShrine.ChargeProgress.ToString("F2"));
            }

            // Breakable pot.
            BreakablePot pot = Object.FindFirstObjectByType<BreakablePot>();
            if (pot != null)
            {
                pot.TakeHit();
                yield return Frames(2);
                Live("S8 pot hitsTaken=" + pot.HitsTaken + "/" + pot.MaxHits + " consumed=" + pot.Consumed);
            }

            // Paid chest: opening is driven by the E key inside Chest.Tick, so a
            // headless probe cannot press it; verify the escalating cost table instead.
            Chest chest = Object.FindFirstObjectByType<Chest>();
            director.AddGold(500);
            int goldBeforeChest = director.Gold;
            if (chest != null)
            {
                Blocked("S8 paidChestInteract", "Chest opens on E key input (Chest.Tick), no OS input in headless probe");
                Live("S8 paidChest gold=" + goldBeforeChest + " cost=" + chest.Cost +
                     " costTable=" + string.Join(",", Enumerable.Range(0, 5).Select(GameDirector.ChestCost)));
            }

            // Gold shop purchase: real OnShopOpened path.
            director.AddGold(100);
            int goldBeforeShop = director.Gold;
            int itemsBefore = player.Items.Count;
            InvokePrivate(director, "OnShopOpened", ShopNpc.GoldShopId);
            yield return null;
            Live("S8 goldShop gold=" + goldBeforeShop + "->" + director.Gold +
                 " items=" + itemsBefore + "->" + player.Items.Count +
                 " damage=" + player.Stats.Damage.ToString("F2"));
            Check("S8 goldShopSpendsAndGrants", director.Gold == goldBeforeShop - 20 && player.Items.Count == itemsBefore + 1,
                 "cost 20");

            // Level-up offer modal + R/B/X + pick; a 400 XP dump can queue many levels,
            // so drain every pending offer before testing world interactables.
            XpSystem xp = Field<XpSystem>(director, "_xp");
            xp.Add(400);
            yield return Frames(10);
            Live("S8 levelUp state=" + director.Current + " level=" + xp.Level +
                 " offersPresent=" + (Field<object>(director, "_currentOffers") != null));
            yield return Capture("11_levelup_and_tab.png");
            int drain = 0;
            while (director.Current == GameDirector.State.LevelUp && drain++ < 40)
            {
                if (drain == 3) { TryInvoke(director, "RerollOffers"); yield return Frames(2); }
                if (drain == 5) { TryInvoke(director, "BanishFirstOffer"); yield return Frames(2); }
                object pending = Field<object>(director, "_currentOffers");
                if (pending is IList offerList && offerList.Count > 0)
                {
                    InvokePrivate(director, "ChooseOffer", 0);
                    yield return Frames(3);
                }
                else { Blocked("S8 applyOffer", "no offers while LevelUp"); break; }
            }
            yield return new MegaWait(0.15f); // let any 40ms combat hit-stop settle back to timeScale=1
            Live("S8 afterPick state=" + director.Current + " level=" + xp.Level + " drainedOffers=" + drain);
            Check("S8 levelUpExitsToPlaying", director.Current == GameDirector.State.Playing && Mathf.Approximately(Time.timeScale, 1f),
                "state=" + director.Current + " timeScale=" + Time.timeScale);

            // Stage 1 -> 2 transition preserves the snapshot.
            int levelBefore = xp.Level;
            int goldBeforeStage = director.Gold;
            int weaponsBefore = player.Weapons.Count;
            var timeline = Field<StageTimeline>(director, "_timeline");
            InvokePrivate(director, "OnNextStageRequested");
            yield return Frames(15);
            Live("S8 stageAdvance index=" + timeline.StageIndex +
                 " level=" + levelBefore + "->" + xp.Level +
                 " gold=" + goldBeforeStage + "->" + director.Gold +
                 " weapons=" + weaponsBefore + "->" + (director.Player != null ? director.Player.Weapons.Count : -1));
            Check("S8 stageAdvancePreserves", timeline.StageIndex == 1 && xp.Level == levelBefore && director.Gold == goldBeforeStage,
                 "StageSnapshot");

            // Pause / Tab overlay.
            InvokePrivate(director, "Pause");
            yield return null;
            Live("S8 pause state=" + director.Current + " timeScale=" + Time.timeScale);
            InvokePrivate(director, "Resume");
            yield return null;
            TabStatsData stats = (TabStatsData)InvokePrivateResult(director, "BuildTabStats");
            HudInstance.SetTabOverlay(true, stats);
            yield return Frames(2);
            yield return Capture("11b_tab_overlay.png");
            HudInstance.SetTabOverlay(false, default);
            Live("S8 tab stats damage=" + stats.Damage.ToString("F2") + " speed=" + stats.MoveSpeed.ToString("F2") +
                 " banished=" + (stats.Banished ?? "-") + " biome=" + (stats.Biome ?? "-"));

            // Game over + victory screens.
            if (director.Player != null)
            {
                if (!TrySetField(director.Player, "_invuln", 0f)) Blocked("S8 gameOver", "no _invuln field to clear");
                director.Player.Damage(999999, director.Player.transform.position + Vector3.forward);
                yield return Frames(10);
                Live("S8 gameOver state=" + director.Current);
                Check("S8 gameOverState", director.Current == GameDirector.State.GameOver, director.Current.ToString());
            }
            // Victory needs a live run; Game Over already ended the previous one.
            InvokePrivate(director, "StartRun");
            yield return Frames(10);
            TryInvoke(director, "TriggerVictory");
            yield return Frames(10);
            Live("S8 victory state=" + director.Current + " isVictory=" + director.IsVictory);
        }

        // ------------------------------------------------------------ Suite 9

        static IEnumerator Suite9(GameDirector director)
        {
            if (director.Current != GameDirector.State.Playing)
            {
                InvokePrivate(director, "StartRun");
                yield return Frames(15);
            }
            PlayerController player = director.Player;
            if (player == null) { Live("S9 FAIL no player"); yield break; }
            player.SetInvulnerable(900f);
            for (int i = 0; i < 300; i++)
            {
                float angle = i / 300f * Mathf.PI * 2f;
                Vector3 pos = player.transform.position +
                              new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (8f + (i % 5) * 4f);
                InvokePrivateResult(director, "SpawnEnemyAt", EnemyKind.Chaser, pos);
            }
            yield return Frames(3);
            int enemies = CountType<Enemy>();

            int prevVSync = QualitySettings.vSyncCount;
            int prevTargetFps = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 144;
            var gvType = Type.GetType("UnityEditor.GameView,UnityEditor");
            PropertyInfo gvVsyncProp = gvType != null
                ? gvType.GetProperty("vSyncEnabled", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                : null;
            var savedGvVsync = new List<(Object view, bool value)>();
            if (gvType != null && gvVsyncProp != null)
            {
                foreach (Object gv in Resources.FindObjectsOfTypeAll(gvType))
                {
                    if (gv == null) continue;
                    bool prev = (bool)gvVsyncProp.GetValue(gv);
                    savedGvVsync.Add((gv, prev));
                    gvVsyncProp.SetValue(gv, false);
                }
            }

            long memoryBefore = Profiler.GetTotalAllocatedMemoryLong();
            int gcBefore = System.GC.CollectionCount(0);
            var frames = new List<float>(120);
            for (int i = 0; i < 120; i++)
            {
                yield return null;
                frames.Add(Time.unscaledDeltaTime * 1000f);
            }
            long memoryAfter = Profiler.GetTotalAllocatedMemoryLong();
            int gcAfter = System.GC.CollectionCount(0);
            for (int i = 0; i < savedGvVsync.Count; i++)
            {
                if (savedGvVsync[i].view != null && gvVsyncProp != null)
                    gvVsyncProp.SetValue(savedGvVsync[i].view, savedGvVsync[i].value);
            }
            QualitySettings.vSyncCount = prevVSync;
            Application.targetFrameRate = prevTargetFps;
            frames.Sort();
            float average = 0f;
            foreach (float frame in frames) average += frame;
            average /= Mathf.Max(1, frames.Count);
            float p95 = frames[Mathf.Min(frames.Count - 1, Mathf.FloorToInt(frames.Count * 0.95f))];
            float peak = frames[frames.Count - 1];
            Live("S9 horde enemies=" + enemies +
                 " avgMs=" + average.ToString("F2") + " avgFps=" + (1000f / Mathf.Max(0.01f, average)).ToString("F1") +
                 " p95Ms=" + p95.ToString("F2") + " peakMs=" + peak.ToString("F2") +
                 " memDeltaMB=" + ((memoryAfter - memoryBefore) / 1048576.0).ToString("F2") +
                 " gc0Collections=" + (gcAfter - gcBefore));
            yield return Capture("12_horde_300_stress.png");
        }

        static bool TryInvoke(object target, string method, params object[] args)
        {
            if (target == null) return false;
            MethodInfo info = target.GetType().GetMethod(method,
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            if (info == null) return false;
            try { info.Invoke(target, args); return true; }
            catch { return false; }
        }
    }
}
#endif
