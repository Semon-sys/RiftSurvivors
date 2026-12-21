using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RiftSurvivors.Tests
{
    /// <summary>
    /// The Resources folder is the asset manifest: every generated OBJ model, pixel
    /// texture and WAV clip that ships must load in EditMode or the game silently
    /// falls back to primitives / silent audio at runtime.
    /// </summary>
    public class AssetAndAudioManifestTests
    {
        static readonly string[] ManifestExtensions = { ".obj", ".png", ".wav" };

        static IEnumerable<(string resourcePath, string extension)> Manifest()
        {
            string root = Path.Combine(Application.dataPath, "Rift", "Resources");
            foreach (string file in Directory.GetFiles(root, "*.*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file).ToLowerInvariant();
                if (Array.IndexOf(ManifestExtensions, extension) < 0) continue;
                string relative = file.Substring(root.Length + 1);
                string resourcePath = Path.ChangeExtension(relative, null).Replace('\\', '/');
                yield return (resourcePath, extension);
            }
        }

        [Test]
        public void EveryManifestAssetLoadsFromResources()
        {
            int checkedAssets = 0;
            var perExtension = new Dictionary<string, int>();
            foreach ((string resourcePath, string extension) in Manifest())
            {
                Object asset = Resources.Load(resourcePath);
                Assert.IsNotNull(asset, "Resources.Load failed for " + resourcePath + extension);
                checkedAssets++;
                perExtension.TryGetValue(extension, out int count);
                perExtension[extension] = count + 1;
            }

            Assert.Greater(checkedAssets, 50, "the manifest scan must actually find the generated asset set");
            foreach (string extension in ManifestExtensions)
            {
                perExtension.TryGetValue(extension, out int count);
                Assert.Greater(count, 0, "no " + extension + " assets were checked");
            }
        }

        [Test]
        public void BossMusicIsAValidAudioClip()
        {
            AudioClip clip = Resources.Load<AudioClip>("Audio/Music/bgm_boss");
            Assert.IsNotNull(clip, "bgm_boss.wav is missing from Resources/Audio/Music");
            Assert.AreEqual("bgm_boss", clip.name);
            Assert.Greater(clip.length, 0f);
            Assert.Greater(clip.frequency, 0);
            Assert.GreaterOrEqual(clip.channels, 1);
            Assert.Greater(clip.samples, 0);
        }
    }
}
