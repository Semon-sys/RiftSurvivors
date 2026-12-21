using RiftSurvivors.Content;
using RiftSurvivors.Gameplay;
using RiftSurvivors.Gameplay.Abilities;
using UnityEngine;

GameDirector director = GameDirector.I;
if (director == null || director.Player == null) return "no player";
AbilityRunner abilities = director.Player.GetComponentInChildren<AbilityRunner>();
SummonerRunner summoner = director.Player.GetComponentInChildren<SummonerRunner>();
KeystoneEngine keystone = director.Player.GetComponentInChildren<KeystoneEngine>();
if (abilities == null) return "no AbilityRunner";
abilities.Level = 16;
bool unlocked = abilities.IsUnlocked(AbilitySlot.Ultimate);
bool cast = abilities.TryCast(AbilitySlot.Ultimate);
bool primary = abilities.TryCast(AbilitySlot.Primary);
Enemy[] enemies = Object.FindObjectsByType<Enemy>(FindObjectsInactive.Exclude);
return "kit " + abilities.Kit.Name
       + " | ultUnlocked " + unlocked + " ultCast " + cast + " primaryCast " + primary
       + " | haste " + abilities.AbilityHaste.ToString("F0")
       + " | summoner " + (summoner != null)
       + " | keystone " + (keystone != null ? keystone.Keystone.ToString() : "none")
       + " | enemies " + enemies.Length;
