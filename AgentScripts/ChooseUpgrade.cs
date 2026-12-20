using System.Reflection;
using RiftSurvivors.Gameplay;

GameDirector director = GameDirector.I;
MethodInfo choose = typeof(GameDirector).GetMethod("ChooseUpgrade", BindingFlags.NonPublic | BindingFlags.Instance);
choose.Invoke(director, new object[] { 0 });
return director.Current;
