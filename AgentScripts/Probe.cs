using System.Text;
using RiftSurvivors.Gameplay;
using UnityEngine;

var sb = new StringBuilder();
Camera cam = Camera.main;
if (cam == null)
{
    sb.AppendLine("cam: NULL");
}
else
{
    sb.AppendLine("cam pos " + cam.transform.position + " rot " + cam.transform.eulerAngles + " fov " + cam.fieldOfView);
}
GameObject player = GameObject.Find("Player");
sb.AppendLine("player " + (player != null ? player.transform.position.ToString() : "NULL"));
var director = GameDirector.I;
sb.AppendLine("director " + (director != null ? director.Current.ToString() : "NULL"));
Enemy[] enemies = Object.FindObjectsByType<Enemy>(FindObjectsSortMode.None);
sb.AppendLine("enemies " + enemies.Length);
for (int i = 0; i < Mathf.Min(enemies.Length, 8); i++)
    sb.AppendLine("  " + enemies[i].name + " " + enemies[i].transform.position);
GameObject ground = GameObject.Find("Ground");
sb.AppendLine("ground " + (ground != null ? ground.transform.position + " scale " + ground.transform.localScale : "NULL"));
return sb.ToString();
