using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AlienDefense.EditorTools.Campaign
{
    /// <summary>Camera quality gate: renders the open level from the real gameplay camera pose (offset from the UFO
    /// ~(15.7, 18.3, 0), pitch 50, yaw 270, FOV 40) at portrait resolution, with post-processing, into PNGs under
    /// Logs/CampaignCaptures (outside Assets - never shipped). Edit mode, no Play needed.</summary>
    public static class CampaignCapture
    {
        public static readonly Vector3 GameplayOffset = new Vector3(15.7f, 18.3f, 0f);

        public static List<string> Capture(string label, IList<Vector3> ufoPositions, int width = 720, int height = 1560, float fov = 40f, Vector3? offset = null)
        {
            var files = new List<string>();
            string folder = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Logs", "CampaignCaptures");
            Directory.CreateDirectory(folder);
            Camera main = Camera.main;
            var go = new GameObject("CampaignCaptureCamera") { hideFlags = HideFlags.HideAndDontSave };
            var camera = go.AddComponent<Camera>();
            if (main != null)
            {
                camera.CopyFrom(main);
            }

            camera.fieldOfView = fov;
            camera.aspect = width / (float)height;
            camera.enabled = false;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                for (int i = 0; i < ufoPositions.Count; i++)
                {
                    Vector3 target = ufoPositions[i];
                    go.transform.position = target + (offset ?? GameplayOffset);
                    go.transform.rotation = Quaternion.LookRotation(target - go.transform.position, Vector3.up);
                    camera.targetTexture = rt;
                    camera.Render();
                    RenderTexture.active = rt;
                    texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                    texture.Apply();
                    RenderTexture.active = null;
                    string file = Path.Combine(folder, label + "_" + i.ToString("00") + ".png");
                    File.WriteAllBytes(file, texture.EncodeToPNG());
                    files.Add(file);
                }
            }
            finally
            {
                camera.targetTexture = null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(texture);
                Object.DestroyImmediate(go);
            }

            return files;
        }
    }
}
