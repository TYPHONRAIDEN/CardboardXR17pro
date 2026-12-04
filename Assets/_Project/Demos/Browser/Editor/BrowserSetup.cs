using CardboardXR.Demos;
using CardboardXR.Demos.Browser;
using UnityEngine;

namespace ProjectBootstrap
{
    class BrowserSetup : DemoSetup
    {
        public override string Name => "Browser";
        public override int Order => 25;

        public override DemoCatalog.Entry Entry => new()
        {
            Id = "browser",
            Title = "Spatial Browser",
            Description = "Vision Pro-style floating passthrough web browser with YouTube and full web support.",
            Tagline = "Browse YouTube and the web in floating passthrough.",
            Icon = "public",
            Tint = new Color(0.20f, 0.58f, 0.98f),
            Requirements = new DemoRequirements { SixDof = Need.On, Passthrough = Need.On, Hands = Need.On },
        };

        public override void BuildScene(string folder)
        {
            new GameObject("Browser Demo").AddComponent<BrowserDemo>();
        }
    }
}
