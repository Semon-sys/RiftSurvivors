using System.Reflection;
using RiftSurvivors.Gameplay;

GameDirector director = GameDirector.I;
MethodInfo begin = typeof(GameDirector).GetMethod("BeginLevelUp", BindingFlags.NonPublic | BindingFlags.Instance);
begin.Invoke(director, null);
return director.Current;
