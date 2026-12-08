using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public class StarDatabaseLoader
{
    public const byte xorKey = 12; //encoder key

    // public maps for StarGenerator
    public Dictionary<uint, SkyObject> pointDict = new Dictionary<uint, SkyObject>();
    public Dictionary<string, ConstellationInfo> constellationDict = new Dictionary<string, ConstellationInfo>();
    public List<StarsLinkItem> linkList = new List<StarsLinkItem>(); //must be a list: couple of lines with the same constellation ID!

    public int TotalStars => pointDict.Values.OfType<Star>().Count();
    public int TotalConstellations => constellationDict.Values.Count(item => item.type == LinkType.CONSTELLATION);

    // --- READING FROM .DAT FILE ---
    public bool LoadFromDat(byte[] fileData)
    {
        //clear list to force re-reading from bin
        //so names are in the right version
        pointDict.Clear();
        constellationDict.Clear();
        linkList.Clear();
#if !STARGATTO_PDF
        CatalogSharedData.Clear();
#endif

        try
        {
            //using (BinaryReader reader = new BinaryReader(File.Open(datFilePath, FileMode.Open)))
            using (MemoryStream ms = new MemoryStream(fileData))
            using (BinaryReader reader = new BinaryReader(ms))
            {
                // 1. Read star DB
                uint starCount = reader.ReadUInt32();
                CustomLogger.Log($"[DB-R] n° stelle: {starCount}");
                for (uint i = 0; i < starCount; i++)
                {
                    Star star = new Star();
                    star.id = reader.ReadUInt32();
                    star.hr = reader.ReadUInt32();
                    star.name = ObfuscateString(reader.ReadString());
                    star.mag = reader.ReadSingle();
                    star.absMag = reader.ReadSingle();
                    float x = reader.ReadSingle();
                    float y = reader.ReadSingle();
                    float z = reader.ReadSingle();
                    star.posJ2000 = new UnityEngine.Vector3(x, y, z);
#if USE_DB_ANGULAR_VALUES
                    star.ra = reader.ReadSingle();
                    star.dec = reader.ReadSingle();
                    star.dist = reader.ReadSingle();
#else
                    float vx = reader.ReadSingle();
                    float vy = reader.ReadSingle();
                    float vz = reader.ReadSingle();
                    star.vel = new UnityEngine.Vector3(vx, vy, vz);
#endif
                    star.colorIndexBV = reader.ReadSingle();
                    star.binMain = reader.ReadUInt32();
                    star.binInd = reader.ReadByte();
                    star.mainStar = reader.ReadBoolean();
                    star.idsBins[0] = reader.ReadUInt32();
                    star.idsBins[1] = reader.ReadUInt32();
                    star.binCount = reader.ReadByte();

                    star.UpdatePos();
                    pointDict.Add(star.id, star);
                }
                CustomLogger.Log($"[DB-R] lettura stelle: {pointDict.Values.OfType<Star>().Count()}");

                // 1B. Read planet DB
                uint planetCount = reader.ReadUInt32();
                CustomLogger.Log($"[DB-R] n° pianeti: {planetCount}");
                for (uint p = 0; p < planetCount; p++)
                {
                    uint pId = reader.ReadUInt32();
                    string engName = ObfuscateString(reader.ReadString());
                    string descr = ObfuscateString(reader.ReadString());
                    string name = ObfuscateString(reader.ReadString());
                    float absMag = reader.ReadSingle();
                    float bv = reader.ReadSingle();
                    float vr = reader.ReadSingle();
                    double a = reader.ReadDouble();
                    double e = reader.ReadDouble();
                    double i = reader.ReadDouble();
                    double L = reader.ReadDouble();
                    double w = reader.ReadDouble();
                    double O = reader.ReadDouble();

                    double a_dot = reader.ReadDouble();
                    double e_dot = reader.ReadDouble();
                    double i_dot = reader.ReadDouble();
                    double L_dot = reader.ReadDouble();
                    double w_dot = reader.ReadDouble();
                    double O_dot = reader.ReadDouble();

                    float b = reader.ReadSingle();
                    float c = reader.ReadSingle();
                    float s = reader.ReadSingle();
                    float f = reader.ReadSingle();

                    Planet planet = new(a, e, i, L, w, O);
                    planet.engName = engName;
                    planet.descr = descr;
                    planet.name = name;
                    planet.id = pId; //id
                    planet.colorIndexBV = bv; //planets bv index from Wikipedia
                    planet.colorIndexVR = vr;
                    planet.absMag = absMag;  //planets absolute mag from Wikipedia, mag will be calculated in UpdatePos
                    planet.assignPlanetId(); //from engName
                    planet.SetOrbitalParamDot(a_dot, e_dot, i_dot, L_dot, w_dot, O_dot);
                    planet.SetAdditionalTerms(b, c, s, f);

                    planet.UpdatePos();
                    pointDict.Add(planet.id, planet);

                }
                CustomLogger.Log($"[DB-R] lettura pianeti: {pointDict.Values.OfType<Planet>().Count()}");

                // 2. Read constellation DB
                uint constCount = reader.ReadUInt32();
                CustomLogger.Log($"[DB-R] n° costellazioni: {constCount}");
                for (uint i = 0; i < constCount; i++)
                {
                    ConstellationInfo info = new();
                    info.id = ObfuscateString(reader.ReadString());
                    info.itaName = ObfuscateString(reader.ReadString());
                    info.engName = ObfuscateString(reader.ReadString());
                    info.meaning = ObfuscateString(reader.ReadString(), xorKey);
                    info.hemisphere = ObfuscateString(reader.ReadString(), xorKey);
                    info.type = (LinkType)reader.ReadByte();
                    info.colorStr = ObfuscateString(reader.ReadString(), xorKey);
                    if (info.type is LinkType.ASTERISM or LinkType.GEOMETRY)
                    {
                        //Trim() removes invisible \n o \r
                        if (!ColorUtility.TryParseHtmlString(info.colorStr.Trim(), out Color tempColor))
                        {
                            info.color = Color.clear; //protection
                        }
                        else
                            info.color = tempColor;
                    }

                    constellationDict.Add(info.id, info);
                }
                CustomLogger.Log($"[DB-R] lettura costellazioni: {constellationDict.Count}");

                // 3. Read lines DB
                uint linkCount = reader.ReadUInt32();
                CustomLogger.Log($"[DB-R] n° linee: {linkCount}");
                for (uint i = 0; i < linkCount; i++)
                {
                    StarsLinkItem link = new();
                    link.identifier = ObfuscateString(reader.ReadString());
                    link.startId = reader.ReadUInt32();
                    link.endId = reader.ReadUInt32();
                    //link.type = (LinkType)reader.ReadByte();

                    linkList.Add(link);
                }
                CustomLogger.Log($"[DB-R] lettura linee: {linkList.Count}");

            }

            CustomLogger.Log($"Caricamento .DAT completato: {pointDict.Count} stelle, {constellationDict.Count} costellazioni, {linkList.Count} linee.");
            return true;
        }
        catch (System.Exception e)
        {
            CustomLogger.LogError("Errore durante il parsing dei dati: " + e.Message);
            return false;
        }
    }

    // Symmetric XOR function to encode/decode string in bin file
    public string ObfuscateString(string input, int key = 0)
    {
        //int a;
        if (string.IsNullOrEmpty(input))
            return input;
        if (input == "\"\"")
            return "";
        if (key == 0)
            return input;

        //if (input == "\"\"")
        //    a = 1;

        char[] chars = input.ToCharArray();
        for (int i = 0; i < chars.Length; i++)
        {
            // Apply to all chars XOR with key
            chars[i] = (char)(chars[i] ^ key);
        }
        return new string(chars);
    }

}
