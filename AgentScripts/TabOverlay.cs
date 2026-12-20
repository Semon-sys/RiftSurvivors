using RiftSurvivors.Gameplay;
using RiftSurvivors.UI;
using UnityEngine;

GameDirector director = GameDirector.I;
if (director == null || director.Player == null) return "no player";
Hud hud = Object.FindAnyObjectByType<Hud>();
var stats = new TabStatsData
{
    Damage = director.Player.Stats.Damage,
    AttackSpeed = director.Player.Stats.FireRate,
    CritChance = director.Player.Stats.CritChance,
    Luck = 0f,
    MoveSpeed = director.Player.Stats.MoveSpeed,
    Armor = director.Player.Stats.Armor,
    Difficulty = 1,
    Banished = "none"
};
hud.SetTabOverlay(true, stats);
return "tab overlay shown";
