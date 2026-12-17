using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace AntingAnting.Editor
{
    [InitializeOnLoad]
    static class VerifyOriginalComicImportOnce
    {
        const string Marker = "Verification/Pending original comic check.txt";
        static VerifyOriginalComicImportOnce() { if (File.Exists(Marker)) EditorApplication.update += Run; }

        static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(Marker)) return;
            EditorApplication.update -= Run;
            var testRequest = File.ReadAllLines(Marker);
            var report = new StringBuilder("Sheet,Pixels,DifferentRGBPixels,MaximumChannelDifference\n");
            try
            {
                foreach (var file in Directory.GetFiles("Assets/JuanChronicles/Resources/Chronicles/Comics", "*.png").OrderBy(p => p))
                {
                    string path = file.Replace('\\', '/');
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                    var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    var original = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                    if (!original.LoadImage(File.ReadAllBytes(path))) throw new IOException("Failed to decode " + path);
                    if (original.width != imported.width || original.height != imported.height) throw new IOException("Unexpected import dimensions for " + path);
                    var before = Read(original);
                    var after = Read(imported);
                    UnityEngine.Object.DestroyImmediate(original);
                    int different = 0, max = 0;
                    for (int i = 0; i < before.Length; i++)
                    {
                        var a = before[i]; var b = after[i];
                        int difference = Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b)));
                        if (difference != 0) different++;
                        max = Math.Max(max, difference);
                    }
                    report.AppendLine(Path.GetFileName(path) + "," + before.Length + "," + different + "," + max);
                }
            }
            catch (Exception e) { report.AppendLine(e.ToString()); }
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/Original comic import.csv", report.ToString());
            File.Delete(Marker);
            if (testRequest.Length > 0 && (!File.Exists("Temp/RunJuanCampaignQA") ||
                File.ReadLines("Temp/RunJuanCampaignQA").FirstOrDefault() == testRequest[0]))
                File.WriteAllLines("Temp/RunJuanCampaignQA", testRequest);
        }

        static Color32[] Read(Texture2D source)
        {
            var previous = RenderTexture.active;
            bool gamma = GL.sRGBWrite;
            var target = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            var read = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false, true);
            try
            {
                GL.sRGBWrite = false;
                Graphics.Blit(source, target);
                RenderTexture.active = target;
                read.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0, false);
                return read.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                GL.sRGBWrite = gamma;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(read);
            }
        }
    }
}
