using System;
using System.Reflection;
using RiftSurvivors.Gameplay;
using RiftSurvivors.UI;

GameDirector director = GameDirector.I;
string name = System.IO.File.ReadAllText("AgentScripts/ui_screen.txt").Trim();
UiScreen screen = (UiScreen)Enum.Parse(typeof(UiScreen), name);

MethodInfo enterMenu = typeof(GameDirector).GetMethod("EnterMenu", BindingFlags.NonPublic | BindingFlags.Instance);
enterMenu.Invoke(director, null);
MethodInfo show = typeof(GameDirector).GetMethod("ShowMenuScreen", BindingFlags.NonPublic | BindingFlags.Instance);
show.Invoke(director, new object[] { screen });
return "screen " + screen + " state " + director.Current;
