using System.Reflection;
using System.Text;
using RiftSurvivors.Gameplay;
using UnityEngine;

GameDirector director = GameDirector.I;
Enemy[] enemies = Object.FindObjectsByType<Enemy>(FindObjectsInactive.Exclude);
int kills = (int)typeof(GameDirector).GetField("_kills", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(director);
var sb = new StringBuilder();
foreach (var w in director.Player.Weapons) sb.Append(w.Def.Name).Append(" L").Append(w.Level).Append(" t").Append(w.Timer.ToString("F2")).Append("; ");
sb.Append(" | kills ").Append(kills).Append(" | enemies ").Append(enemies.Length).Append(" | hp ").Append(director.Player.Hp).Append(" | dist/hp:");
Vector3 p = director.Player.transform.position;
foreach (var e in enemies) sb.Append(' ').Append(Vector3.Distance(e.transform.position, p).ToString("F1")).Append('/').Append(e.Hp.ToString("F1"));
return sb.ToString();
