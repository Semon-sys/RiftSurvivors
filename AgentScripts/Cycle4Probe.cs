using RiftSurvivors.Gameplay;
using RiftSurvivors.World;
using UnityEngine;

GameDirector director = GameDirector.I;
if (director == null || director.Player == null) return "no player";
int camps = Object.FindObjectsByType<JungleCamp>(FindObjectsInactive.Exclude).Length;
int drakes = Object.FindObjectsByType<ElementalDrake>(FindObjectsInactive.Exclude).Length;
int brushes = Object.FindObjectsByType<StealthBrush>(FindObjectsInactive.Exclude).Length;
int pits = Object.FindObjectsByType<RiftPit>(FindObjectsInactive.Exclude).Length;
DrakeDirector drakeDirector = Object.FindAnyObjectByType<DrakeDirector>();
return "camps " + camps + " drakes " + drakes + " brushes " + brushes + " pits " + pits
       + " drakeDirector " + (drakeDirector != null)
       + " state " + director.Current;
