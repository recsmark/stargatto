using System.Collections.Generic;

public static class CatalogSharedData
{
    public static Dictionary<uint, SkyObject> pointCopy { get; private set; }
    public static Dictionary<string, ConstellationInfo> constellationCopy { get; private set; }
    public static List<StarsLinkItem> LinksCopy { get; private set; }

    public static bool IsInitialized => pointCopy != null && constellationCopy != null && LinksCopy != null;

    /// Save dictionary refs (O(1))
    public static void SetData(
        Dictionary<uint, SkyObject> points,
        Dictionary<string, ConstellationInfo> constellations,
        List<StarsLinkItem> links)
    {
        pointCopy = points;
        constellationCopy = constellations;
        LinksCopy = links != null
            ? new List<StarsLinkItem>(links)
            : new List<StarsLinkItem>();
    }

    public static void LoadData(
    out Dictionary<uint, SkyObject> points,
    out Dictionary<string, ConstellationInfo> consts,
    out List<StarsLinkItem> links)
    {
        points = pointCopy;
        consts = constellationCopy;
        links = LinksCopy;
    }

    public static void Clear()
    {
        pointCopy = null;
        constellationCopy = null;
        LinksCopy = null;
    }
}