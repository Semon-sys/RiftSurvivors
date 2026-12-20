using System.Reflection;
using RiftSurvivors.Gameplay;

RiftSurvivors.Gameplay.GameDirector director = GameDirector.I;
MethodInfo startRun = typeof(GameDirector).GetMethod("StartRun", BindingFlags.NonPublic | BindingFlags.Instance);
startRun.Invoke(director, null);
return director.Current;
