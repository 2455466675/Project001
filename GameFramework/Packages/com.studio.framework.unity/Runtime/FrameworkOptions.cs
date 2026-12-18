using UnityEngine;

namespace GameFramework.Framework.Runtime
{
    [CreateAssetMenu(menuName = "Framework/Startup Options")]
    public sealed class FrameworkOptions : ScriptableObject
    {
        public string dataFolder = "Framework";
        public string sampleScene = "FrameworkSample";
        public string catalogAddress = "Framework/Catalog";
        public string initialLanguage = "en";
        public bool fileLogging = true;
    }
}
