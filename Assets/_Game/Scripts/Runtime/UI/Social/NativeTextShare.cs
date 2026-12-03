using System;
using UnityEngine;

namespace AlienDefense.UI.Social
{
    /// <summary>Android share sheet for a short plain text (ACTION_SEND). Nothing else is attached. Returns false where no
    /// share sheet exists (Editor, other platforms) - the caller then copies the text instead.</summary>
    public static class NativeTextShare
    {
        public static bool IsSupported =>
#if UNITY_ANDROID && !UNITY_EDITOR
            true;
#else
            false;
#endif

        public static bool TryShare(string text, string chooserTitle)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var intentClass = new AndroidJavaClass("android.content.Intent"))
                using (var intent = new AndroidJavaObject("android.content.Intent"))
                using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    intent.Call<AndroidJavaObject>("setAction", intentClass.GetStatic<string>("ACTION_SEND")).Dispose();
                    intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra", intentClass.GetStatic<string>("EXTRA_TEXT"), text).Dispose();
                    using (AndroidJavaObject chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, chooserTitle))
                    {
                        activity.Call("startActivity", chooser);
                    }
                }

                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Social] share sheet not available: " + e.GetType().Name);
                return false;
            }
#else
            return false;
#endif
        }
    }
}
