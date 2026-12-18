using GameFramework.Framework.Runtime;
using UnityEditor;

namespace Studio.FrameworkEditor
{
    public static class ExtendedSample
    {
        [MenuItem("Framework/Create/Extended")]
        public static void Create() => FrameworkProject.Generate<ExtendedRunner>("Extended");
    }
}
