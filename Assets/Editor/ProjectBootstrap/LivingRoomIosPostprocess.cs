#if UNITY_IOS
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.iOS.Xcode;

namespace ProjectBootstrap
{
    static class LivingRoomIosPostprocess
    {
        [PostProcessBuild(200)]
        static void AddWebKit(BuildTarget target, string path)
        {
            if (target != BuildTarget.iOS)
                return;
            var projectPath = PBXProject.GetPBXProjectPath(path);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            project.AddFrameworkToProject(project.GetUnityFrameworkTargetGuid(), "WebKit.framework", false);
            project.WriteToFile(projectPath);
        }
    }
}
#endif
