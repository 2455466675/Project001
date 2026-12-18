using GameFramework.Framework.Runtime;
using UnityEditor;

namespace Studio.FrameworkEditor
{
    public static class StandardSample
    {
        [MenuItem("Framework/Create/StandardPC")]
        public static void Create() => FrameworkProject.Generate<StandardRunner>("StandardPC");
    }
}
