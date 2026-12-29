// ============================================================
//  VRC Outfit Batch Uploader — which uploads a batch consists of
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  Uploads are grouped by platform and start with the platform
//  Unity is on, because every switch costs a reimport and a
//  script reload.
// ============================================================

using System.Collections.Generic;
using System.Linq;

namespace ShiroTools
{
    /// <summary>What the planner needs to know about one outfit or variant.</summary>
    internal struct PlannedOutfit
    {
        public string Name;
        public string BlueprintId;
        public bool Windows;
        public bool Android;
        public bool IOS;

        public bool HasPlatform => Windows || Android || IOS;

        public bool BuildsFor(UploadPlatform platform) =>
            platform == UploadPlatform.Windows ? Windows :
            platform == UploadPlatform.Android ? Android : IOS;
    }

    internal static class UploadPlanner
    {
        private static readonly UploadPlatform[] ALL = { UploadPlatform.Windows, UploadPlatform.Android, UploadPlatform.iOS };

        public static List<UploadPlatform> PlatformOrder(UploadPlatform current)
        {
            var order = new List<UploadPlatform> { current };
            order.AddRange(ALL.Where(p => p != current));
            return order;
        }

        /// <summary>One upload per outfit and platform. An outfit without any platform ticked goes to
        /// the platform Unity is on.</summary>
        public static List<UploadItem> Plan(IEnumerable<PlannedOutfit> outfits, UploadPlatform current)
        {
            var list = outfits.ToList();
            var items = new List<UploadItem>();
            foreach (var platform in PlatformOrder(current))
                foreach (var outfit in list)
                    if (outfit.BuildsFor(platform) || (!outfit.HasPlatform && platform == current))
                        items.Add(new UploadItem
                        {
                            outfit = outfit.Name,
                            blueprintId = outfit.BlueprintId ?? "",
                            platform = platform
                        });
            return items;
        }
    }
}
