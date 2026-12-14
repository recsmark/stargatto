using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq; // needed for Map.All
using Unity.Collections.LowLevel.Unsafe; // needed for WebGL
using UnityEngine;
using UnityEngine.Networking;

public class StarDatabase: MonoBehaviour
{
    
    public readonly float maxNakedEyeMagnitude = 5.5f; //should be 6.5f
    const uint maxStars = 3000;

    //referencing dictionary inside core
    public StarDatabaseLoader core = new();
    public Dictionary<uint, SkyObject> pointDict => core.pointDict;
    public Dictionary<string, ConstellationInfo> constellationDict => core.constellationDict;
    public List<StarsLinkItem> linkList => core.linkList;
    private const byte xorKey = StarDatabaseLoader.xorKey;
    private string ObfuscateString(string input, int key = 0)
    => core.ObfuscateString(input, key);


    private class StarCsvIndices
    {
        public readonly string fileName = "hyg_v42.csv"; //https://www.astronexus.com/projects/hyg
        public readonly char separator = ',';
        //https://www.astronexus.com/projects/hyg-details
        const string hrStr = "hr"; //hr -> Harvard Revised catalog, which is the same as its number in the Yale Bright Star Catalog
                                   //hip ->  hipparcos ID
        const string idStr = "id"; //primary id in this database
        const string nameStr = "proper"; //common name
        const string magStr = "Mag"; //apparent magnitude
        const string absMagStr = "absMag"; //absolute magnitude (from 10 pc)
#if USE_DB_ANGULAR_VALUES
        const string raStr = "RA"; //right ascension for epoch and equinox 2000.0
        const string decStr = "Dec"; //declination for epoch and equinox 2000.0
        const string distStr = "dist"; //distance ([pc] from catalogue)
#else
        const string cartVelStr = "vx"; //cartesian velocity (y,z following) [pc/cy]
#endif
        const string cartStr = "x"; //cartesian coordinates (y,z following) [pc]
        const string colStr = "CI"; //color index when known
        const string conStr = "con"; //std const abbreviation
        const string binIndStr = "comp"; //if the star is the 2nd/3rd star in a system, the number is > 1
        const string binMainStr = "comp_primary"; //if the star is the 2nd/3rd star in a system, != from id
        
        const string baseStr = "base"; //alternative/catalogue name

        // -1 as null idx
        public Dictionary<string, int> indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { hrStr, -1 },
            { idStr, -1 },
            { nameStr, -1 },
            { magStr, -1 },
            { absMagStr, -1 },
            { cartStr, -1 },
#if !USE_DB_ANGULAR_VALUES
            { cartVelStr, -1 },
#else
            { raStr, -1 },
            { decStr, -1 },
            { distStr, -1 },
#endif
            { colStr, -1 },
            { conStr, -1 },
            { binIndStr, -1 },
            { binMainStr, -1 },
            { baseStr, -1 }
        };

        // reading shortCut
        public int hr => indices[hrStr];
        public int id => indices[idStr];
        public int name => indices[nameStr];
        public int mag => indices[magStr];
        public int absMag => indices[absMagStr];
        public int x => indices[cartStr];
        public int y => indices[cartStr] + 1;
        public int z => indices[cartStr] + 2;
#if !USE_DB_ANGULAR_VALUES
        public int vx => indices[cartVelStr];
        public int vy => indices[cartVelStr] + 1;
        public int vz => indices[cartVelStr] + 2;
#else
        public int ra => indices[raStr];
        public int dec => indices[decStr];
        public int dist => indices[distStr];
#endif
        public int color => indices[colStr];
        public int con => indices[conStr];
        public int binInd => indices[binIndStr];
        public int binMain => indices[binMainStr];
        public int nbase => indices[baseStr];

        public bool IsValid()
        {
            return indices.Values.All(val => val > -1);
        }

        public string keyNotValid()
        {
            //return any key not valid
            return indices.FirstOrDefault(item => item.Value == -1).Key ?? "";
        }
    }

    private class ConstCsvIndices
    {
        public readonly string fileName = "constellationsES.csv";
        public readonly char separator = ',';
        const string idStr = "Sigla";//"ID";
        const string itaNameStr = "Costellazione";//"ItaName";
        const string engNameStr = "Nome Inglese";
        const string meanStr = "Origine";//"Meaning";
        const string hemisphStr = "Visibilit"; //"Hemisphere";

        // -1 as null idx
        public Dictionary<string, int> indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { idStr, -1 },
            { itaNameStr, -1 },
            { engNameStr, -1 },
            { meanStr, -1 },
            { hemisphStr, -1 }
        };

        // reading shortCut
        public int id => indices[idStr];
        public int itaName => indices[itaNameStr];
        public int engName => indices[engNameStr];
        public int mean => indices[meanStr];
        public int hemisph => indices[hemisphStr];

        public bool IsValid()
        {
            return indices.Values.All(val => val > -1);
        }

        public string keyNotValid()
        {
            //return any key not valid
            return indices.FirstOrDefault(item => item.Value == -1).Key ?? "";
        }
    }
    
    private class LineCsvIndices
    {
        public readonly string fileName;
        public readonly char separator;

        const string idStr = "abr";
        const string numStr = "nr";
        const string colStr = "hexCol";

        // Customize instance
        public LineCsvIndices(string fileName, char separator = ',')
        {
            this.fileName = fileName;
            this.separator = separator;
        }

        // -1 as null idx
        public Dictionary<string, int> indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { idStr, -1 },
            { numStr, -1 },
            { colStr, -1 }
        };

        // reading shortCut
        public int id => indices[idStr];
        public int num => indices[numStr];
        public int col => indices[colStr];

        public bool IsValid(LinkType type)
        {
            if (type != LinkType.CONSTELLATION)
                return indices.Values.All(val => val > -1);
            else //original constellations does not have col
                return indices.All(item => item.Value > -1 || item.Key == colStr);
        }

        public string keyNotValid()
        {
            //return any key not valid
            return indices.FirstOrDefault(item => item.Value == -1).Key ?? "";
        }
    }

    private class PlanetCsvIndices
    {
        public readonly string fileName = "Planets.csv";
        public readonly char separator = ',';
        const string idStr = "Id"; //also, ENG name
        const string descrStr = "Descr";
        const string nameStr = "Nome";
        const string aMagStr = "absMag";
        const string bvStr = "bv"; //color index (BV)
        const string vrStr = "vr"; //color index (VR)
        const string aStr = "a"; const string aStr_dot = "a_dot";
        const string eStr = "e"; const string eStr_dot = "e_dot";
        const string iStr = "I"; const string iStr_dot = "I_dot";
        const string LStr = "L"; const string LStr_dot = "L_dot";
        const string wStr = "w"; const string wStr_dot = "w_dot";
        const string OStr = "O"; const string OStr_dot = "O_dot";
        const string bStr = "b";
        const string cStr = "c";
        const string sStr = "s";
        const string fStr = "f";

        // -1 as null idx
        public Dictionary<string, int> indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
        {
            { idStr, -1 },
            { descrStr, -1 },
            { nameStr, -1 },
            { aMagStr, -1 },
            { bvStr, -1 },
            { vrStr, -1 },
            { aStr, -1 }, { aStr_dot, -1 },
            { eStr, -1 }, { eStr_dot, -1 },
            { iStr, -1 }, { iStr_dot, -1 },
            { LStr, -1 }, { LStr_dot, -1 },
            { OStr, -1 }, { OStr_dot, -1 },
            { wStr, -1 }, { wStr_dot, -1 },
            { bStr, -1 },
            { cStr, -1 },
            { sStr, -1 },
            { fStr, -1 }
        };

        // reading shortCut
        public int id => indices[idStr];
        public int descr => indices[descrStr];
        public int name => indices[nameStr];
        public int aMag => indices[aMagStr];
        public int bv => indices[bvStr];
        public int vr => indices[vrStr];
        public int a => indices[aStr]; public int a_dot => indices[aStr_dot];
        public int e => indices[eStr]; public int e_dot => indices[eStr_dot];
        public int i => indices[iStr]; public int i_dot => indices[iStr_dot];
        public int L => indices[LStr]; public int L_dot => indices[LStr_dot];
        public int O => indices[OStr]; public int O_dot => indices[OStr_dot];
        public int w => indices[wStr]; public int w_dot => indices[wStr_dot];
        public int b => indices[bStr];
        public int c => indices[cStr];
        public int s => indices[sStr];
        public int f => indices[fStr];


        public bool IsValid()
        {
            return indices.Values.All(val => val > -1);
        }

        public string keyNotValid()
        {
            //return any key not valid
            return indices.FirstOrDefault(item => item.Value == -1).Key ?? "";
        }
    }

    public bool IsReady { get; private set; } = false;
    public float downloadProgress { get; private set; } = 0f; //0f->1f = 100%
    private string datFilePath;
    private string datFileName = "db.dat";

    void Awake()
    {
        InitializeDatabase();
    }

    public void InitializeDatabase()
    {
        if (CatalogSharedData.IsInitialized)
        {
            CustomLogger.Log("Database già in memoria (CatalogSharedData). Salto il ricaricamento.");
            RestoreFromSharedData();
            return;
        }

        bool IsLoaded = false;
        datFilePath = Path.Combine(Application.streamingAssetsPath, datFileName);
        datFilePath = datFilePath.Replace("\\", "/");
//avoid csv reading when deploy as WEBGL + always load DB from csv when in editor to avoid mismatches
#if (!UNITY_WEBGL || UNITY_EDITOR)
        {
            if (!File.Exists(datFilePath))
            {
                CustomLogger.Log("File " + datFileName + " non trovato. Generazione dai CSV...");
            }
            else
            {
                CustomLogger.Log("Sovrascrivo DB. Generazione dai CSV...");
            }

                IsLoaded = ReadFromCsvAndCreateDat();
            if (IsLoaded)
                StartCoroutine(LoadDatabaseRoutine());
        }
#else
            //Assuming .dat present
            StartCoroutine(LoadDatabaseRoutine());
#endif

        if (!IsLoaded)
        {
            CustomLogger.LogWarning("Impossibile avviare la simulazione: il database non è pronto.");
        }
    }

    private void RestoreFromSharedData()
    {
        CatalogSharedData.LoadData(out core.pointDict, out core.constellationDict, out core.linkList);
        downloadProgress = 1f;
        IsReady = true;

        //StartCoroutine(NotifyReadyNextFrame()); //not needed
    }

    //private IEnumerator NotifyReadyNextFrame()
    //{
    //    yield return null;
    //}

    // --- READ FROM .CSV and CREATING .DAT ---
    private bool ReadFromCsvAndCreateDat()
    {
        //--------------------------------
        // STEP 1 - DEFINE CSV FILES
        //-------------------------------

        StarCsvIndices starIdx = new();
        ConstCsvIndices constIdx = new();
        //LinkCsvIndices linkIdx = new LinkCsvIndices();

        //Lines CSVs:

        //1 - proper constellation lines
        //https://github.com/MarcvdSluys/ConstellationLines?tab=readme-ov-file
        //uses ID as YALE BRIGHT STAR CATALOGUE //"constellations.csv";
        LineCsvIndices linkIdx = new LineCsvIndices("ConstellationLines.csv");

        //2 - asterisms
        LineCsvIndices astIdx = new LineCsvIndices("AsterismLines.csv");

        //3 - additional geometries (how to navigate using the stars)
        LineCsvIndices geomIdx = new LineCsvIndices("GeometryLines.csv");

        //4 - Planets
        PlanetCsvIndices planetIdx = new();

        string starsCsvPath = Path.Combine(Application.streamingAssetsPath, "csv", starIdx.fileName);
        string constDataCsvPath = Path.Combine(Application.streamingAssetsPath, "csv", constIdx.fileName);
        string constLinksCsvPath = Path.Combine(Application.streamingAssetsPath, "csv", linkIdx.fileName);

        // Check CSV exist
        if (!File.Exists(starsCsvPath) || !File.Exists(constDataCsvPath) || !File.Exists(constLinksCsvPath))
        {
            CustomLogger.LogError("Impossibile trovare i file CSV necessari in StreamingAssets!");
            return false;
        }

        //--------------------------------
        // STEP 2 - READ CSV
        //-------------------------------

        // 1. Parse Constellation Info CSV
        string[] constLines = File.ReadAllLines(constDataCsvPath);
        string[] constHeader = constLines[0].Split(constIdx.separator);

        MapHeaderIndices(constHeader, constIdx.indices);

        if (!constIdx.IsValid())
        {
            CustomLogger.LogError("Formato " + constIdx.fileName + " non valido: manca " + constIdx.keyNotValid());
            return false;
        }

        for (int i = 1; i < constLines.Length; i++)
        {
            string[] data = constLines[i].Split(constIdx.separator);
            if (data.Length >= constIdx.indices.Count)
            {
                ConstellationInfo info = new();
                info.id = ObfuscateString(data[constIdx.id].ToUpper());
                if (constellationDict.ContainsKey(info.id))
                {
                    CustomLogger.Log("Costellazione con id " + data[constIdx.id].ToUpper() + " duplicata");
                    continue;
                }

                info.itaName = ObfuscateString(data[constIdx.itaName]);
                info.engName = ObfuscateString(data[constIdx.engName]);
                info.meaning = ObfuscateString(data[constIdx.mean], xorKey);
                info.hemisphere = ObfuscateString(data[constIdx.hemisph], xorKey);
                //type and color will be retrieved after
                constellationDict.Add(info.id, info);
            }
        }

        CustomLogger.Log($"caricamento costellazioni: {constellationDict.Count}");

        // 2. Parse Stars CSV
        string[] starLines = File.ReadAllLines(starsCsvPath);
        string[] starHeader = starLines[0].Split(starIdx.separator);

        MapHeaderIndices(starHeader, starIdx.indices);

        if (!starIdx.IsValid())
        {
            CustomLogger.LogError("Formato " + starIdx.fileName + " non valido: manca " + starIdx.keyNotValid());
            return false;
        }

        uint missedStars = 0;
#if USE_DB_ANGULAR_VALUES && DEBUG
        uint raCounter = 0;
        uint decCounter = 0;
        uint distCounter = 0;
#endif
        for (uint i = 1; i < starLines.Length; i++) //  jump header
        {
            string[] data = starLines[i].Split(starIdx.separator);
            if (data.Length >= starIdx.indices.Count)
            {
                if (FilterStar(data, starIdx, constellationDict))
                    continue;

                if (pointDict.Count >= maxStars)
                {
                    missedStars += 1;
                    continue; //safe exit after maxStars stars, TBD filtering
                }

                Star star = new();
                star.id = uint.Parse(data[starIdx.id]);
                star.hr = uint.Parse(data[starIdx.hr]);
                star.mainStar = true;
                star.name = ObfuscateString(data[starIdx.name]);
                star.mag = float.Parse(data[starIdx.mag], CultureInfo.InvariantCulture); //InvariantCulture set -> . as decimal for all users
                star.absMag = float.Parse(data[starIdx.absMag], CultureInfo.InvariantCulture);
                star.posJ2000 = new UnityEngine.Vector3(float.Parse(data[starIdx.x], CultureInfo.InvariantCulture),
                                                        float.Parse(data[starIdx.y], CultureInfo.InvariantCulture),
                                                        float.Parse(data[starIdx.z], CultureInfo.InvariantCulture));
#if !USE_DB_ANGULAR_VALUES
                //interpret velocity as speed in pc/cy instead of pc/yr
                star.vel = new UnityEngine.Vector3(100f * float.Parse(data[starIdx.vx], CultureInfo.InvariantCulture),
                                                   100f * float.Parse(data[starIdx.vy], CultureInfo.InvariantCulture),
                                                   100f * float.Parse(data[starIdx.vz], CultureInfo.InvariantCulture));
#else
                star.ra = float.Parse(data[starIdx.ra], CultureInfo.InvariantCulture);
                star.dec = float.Parse(data[starIdx.dec], CultureInfo.InvariantCulture);
                star.dist = float.Parse(data[starIdx.dist], CultureInfo.InvariantCulture);

#endif
                star.colorIndexBV = float.Parse(data[starIdx.color], CultureInfo.InvariantCulture);
                star.binMain = uint.Parse(data[starIdx.binMain]);
                star.binInd = byte.Parse(data[starIdx.binInd]);

#if USE_DB_ANGULAR_VALUES && DEBUG
                //Calculated ra/dec vs db values
                float ra = star.ra;
                float dec = star.dec;
                float dist = star.dist;

                float calcRa = Mathf.Atan2(star.posJ2000.y, star.posJ2000.x) * Mathf.Rad2Deg / 15f; //[hour]
                if (calcRa < 0f) calcRa += 24f;

                float xyProj = Mathf.Sqrt(star.posJ2000.x * star.posJ2000.x + star.posJ2000.y * star.posJ2000.y);
                float calcDec = Mathf.Atan2(star.posJ2000.z, xyProj) * Mathf.Rad2Deg;

                float raDiff = Mathf.Abs(calcRa - ra);
                if (raDiff > 12f) raDiff = 24f - raDiff; // Es. 23.999h vs 0.001h

                if (raDiff > 0.01f) //OK!
                {
                    CustomLogger.Log($"confronto ra: {calcRa} {ra} = {raDiff}");
                    raCounter++;
                }
                if (Mathf.Abs(calcDec - dec) > 0.01f) //OK!
                {
                    CustomLogger.Log($"confronto dec: {calcDec} {dec} = {Mathf.Abs(calcDec - dec)}");
                    decCounter++;
                }

                if (Mathf.Abs(star.dist - dist) > 0.5f) //OK!
                { 
                    CustomLogger.Log($"confronto R: {star.dist} / {dist} = {Mathf.Abs(star.dist - dist)}");
                    distCounter++;
                }
#endif

                string baseName = ObfuscateString(data[starIdx.nbase]);
                if (string.IsNullOrEmpty(star.name) || star.name == "\"\"")
                    star.name = baseName;

                star.UpdatePos();
                pointDict.Add(star.id, star);
            }
        }

#if USE_DB_ANGULAR_VALUES && DEBUG
        CustomLogger.Log($"Discrepanze ra: {raCounter}");
        CustomLogger.Log($"Discrepanze dec: {decCounter}");
        CustomLogger.Log($"Discrepanze R: {distCounter}");
#endif

        //check for binaries TBD refinition
        foreach (var obj in pointDict)
        {
            if (obj.Value is Star star)
            {
                if (star.binMain != 0 && star.binMain != star.id && star.binInd > 1)
                {
                    //binary found
                    star.mainStar = false;
                    //insert id in the binary array of the main star, if exist (TBD filter)
                    if (pointDict.ContainsKey(star.binMain))
                    {
                        //main stars have binInd == 1
                        //secondary stars have 2 or 3
                        Star mainStar = pointDict[star.binMain] as Star;
                        mainStar.idsBins[star.binInd - 2] = star.id;
                        ++mainStar.binCount; //update counter
                    }
                }
            }
        }

        CustomLogger.Log($"caricamento stelle: {pointDict.Count}");

        if (missedStars > 0)
            CustomLogger.LogWarning("Massimo di stelle raggiunto a " + maxStars.ToString() + " mancherebbero " + missedStars.ToString());

        // 2B. Parse Planets CSV
        string planetCsvPath = Path.Combine(Application.streamingAssetsPath, "csv", planetIdx.fileName);

        string[] planetLines = File.ReadAllLines(planetCsvPath);
        string[] planetHeader = planetLines[0].Split(planetIdx.separator);

        MapHeaderIndices(planetHeader, planetIdx.indices);

        if (!planetIdx.IsValid())
        {
            CustomLogger.LogError("Formato " + planetIdx.fileName + " non valido: manca " + planetIdx.keyNotValid());
        }
        else
        {
            for (uint p = 1; p < planetLines.Length; p++) //  jump header
            {
                string[] data = planetLines[p].Split(planetIdx.separator);
                if (data.Length >= planetIdx.indices.Count)
                {
                    string engName = ObfuscateString(data[planetIdx.id]);
                    string descr = ObfuscateString(data[planetIdx.descr]);
                    string name = ObfuscateString(data[planetIdx.name]);
                    float absMag = float.Parse(data[planetIdx.aMag], CultureInfo.InvariantCulture);
                    float bv = float.Parse(data[planetIdx.bv], CultureInfo.InvariantCulture);
                    float vr = float.Parse(data[planetIdx.vr], CultureInfo.InvariantCulture);
                    double a = double.Parse(data[planetIdx.a], CultureInfo.InvariantCulture);
                    double e = double.Parse(data[planetIdx.e], CultureInfo.InvariantCulture);
                    double i = double.Parse(data[planetIdx.i], CultureInfo.InvariantCulture);
                    double L = double.Parse(data[planetIdx.L], CultureInfo.InvariantCulture);
                    double w = double.Parse(data[planetIdx.w], CultureInfo.InvariantCulture);
                    double O = double.Parse(data[planetIdx.O], CultureInfo.InvariantCulture);

                    double a_dot = double.Parse(data[planetIdx.a_dot], CultureInfo.InvariantCulture);
                    double e_dot = double.Parse(data[planetIdx.e_dot], CultureInfo.InvariantCulture);
                    double i_dot = double.Parse(data[planetIdx.i_dot], CultureInfo.InvariantCulture);
                    double L_dot = double.Parse(data[planetIdx.L_dot], CultureInfo.InvariantCulture);
                    double w_dot = double.Parse(data[planetIdx.w_dot], CultureInfo.InvariantCulture);
                    double O_dot = double.Parse(data[planetIdx.O_dot], CultureInfo.InvariantCulture);

                    float b = float.Parse(data[planetIdx.b], CultureInfo.InvariantCulture);
                    float c = float.Parse(data[planetIdx.c], CultureInfo.InvariantCulture);
                    float s = float.Parse(data[planetIdx.s], CultureInfo.InvariantCulture);
                    float f = float.Parse(data[planetIdx.f], CultureInfo.InvariantCulture);

                    Planet planet = new(a, e, i, L, w, O);
                    planet.engName = engName;
                    planet.descr = descr;
                    planet.name = name;
                    planet.id = (uint)ushort.MaxValue + p; //id 
                    planet.absMag = absMag;  //mag will be calculated in UpdatePos
                    planet.colorIndexBV = bv;
                    planet.colorIndexVR = vr;
                    planet.SetOrbitalParamDot(a_dot, e_dot, i_dot, L_dot, w_dot, O_dot);
                    planet.assignPlanetId(); //from engName
                    planet.SetAdditionalTerms(b, c, s, f);
                    planet.UpdatePos();

                    pointDict.Add(planet.id, planet);
                }
            }
        }

        // 3. Parse Links local function
        uint ParseLinks(string path, LineCsvIndices indices, LinkType type)
        {
            string[] linkLines = File.ReadAllLines(path);
            string[] linkHeader = linkLines[0].Split(indices.separator);

            MapHeaderIndices(linkHeader, indices.indices);

            if (!indices.IsValid(type))
            {
                CustomLogger.LogError("Formato " + indices.fileName + " non valido: manca " + indices.keyNotValid());
                return 0;
            }

            uint lineCount = 0;
            uint counter = 0;
            string color = "000000";
            uint startStarHr = 0; uint endStarHr = 0;

            for (uint i = 1; i < linkLines.Length; i++)
            {
                string[] data = linkLines[i].Split(indices.separator);
                if (data.Length >= indices.indices.Count)
                {
                    lineCount = uint.Parse(data[indices.num]);
                    string cName = ObfuscateString(data[indices.id].ToUpper());
#if UNITY_EDITOR
                    string altName = ObfuscateString(cName); //debug only
                                                             //cName = altName;
#endif
                    if (indices.col > 0)
                    {
                        color = ObfuscateString(data[indices.col].ToUpper());
                    }
                        
                    if (!constellationDict.ContainsKey(cName)) //filter by constellation
                        continue; //next line
                    else
                    {
                        //update properties
                        constellationDict[cName].type = type;
                        constellationDict[cName].colorStr = ObfuscateString(color, xorKey); ;
                    }

                    Star startStar;
                    Star endStar;
                    for (uint startId = 1; startId < lineCount; startId++)
                    {
                        startStarHr = uint.Parse(data[indices.num + startId]);
                        //if (!starDict.ContainsKey(startStar)) now hr is not key
                        startStar = pointDict.Values.OfType <Star>().FirstOrDefault(s => s.hr == startStarHr);
                        if (startStar == null)
                            continue; //advance index

                        //check for a real endline to not miss lines for missing stars
                        uint endId = startId; //because +1 will be added next line
                        do
                        {
                            endId++;
                            endStarHr = uint.Parse(data[indices.num + endId]);
                            endStar = pointDict.Values.OfType<Star>().FirstOrDefault(s => s.hr == endStarHr);
                            if (endStar != null) //valid line found
                                break;
                        }
                        while (endId < lineCount);

                        if (startStar == null || endStar == null)
                            continue; //collapsed line, unneded safety check

                        if (startStar.hr == endStar.hr)
                            continue; //collapsed line, unneded safety check

                        if (startStarHr == 0 || endStarHr == 0)
                            continue; //invalid id

                        //add only referenced stars
                        if (pointDict.ContainsKey(startStar.id) && pointDict.ContainsKey(endStar.id)) //redundant check
                        {
                            StarsLinkItem link = new StarsLinkItem();
                            link.identifier = cName;
                            link.startId = startStar.id;
                            link.endId = endStar.id;
                            linkList.Add(link);
                        }
                    }
                    ++counter;
                }
            }

            return counter;
        }

        uint lines;
        // 3A. Parse Constellations
        lines = ParseLinks(constLinksCsvPath, linkIdx, LinkType.CONSTELLATION);
        if (lines > 0)
            CustomLogger.Log($"[DB-W] elaborazione costellazioni: {lines}");

        // 3B. Parse Asterism and Geometries
        string asterismCsvPath = Path.Combine(Application.streamingAssetsPath, "csv", astIdx.fileName);
        string geometriesCsvPath = Path.Combine(Application.streamingAssetsPath, "csv", geomIdx.fileName);

        if (!File.Exists(asterismCsvPath) || !File.Exists(geometriesCsvPath))
        {
            CustomLogger.LogWarning("Impossibile trovare i file CSV di asterismi o geometrie");
        }

        lines = ParseLinks(asterismCsvPath, linkIdx, LinkType.ASTERISM);
        if (lines > 0)
            CustomLogger.Log($"[DB-W] elaborazione asterismi: {lines}");

        lines = ParseLinks(geometriesCsvPath, linkIdx, LinkType.GEOMETRY);
        if (lines > 0)
            CustomLogger.Log($"[DB-W] elaborazione geometrie: {lines}");

        CustomLogger.Log($"[DB-W] totale linee elaborate: {linkList.Count}");

        // --- SAVING .DAT binary file ---
        using (BinaryWriter writer = new BinaryWriter(File.Open(datFilePath, FileMode.Create)))
        {
            // Stars
            writer.Write(pointDict.Values.OfType<Star>().Count());
            CustomLogger.Log($"[DB-W] scrittura stelle: {pointDict.Values.OfType<Star>().Count()}");
            foreach (Star star in pointDict.Values.OfType<Star>())
            {
                writer.Write(star.id);
                writer.Write(star.hr);
                writer.Write(star.name);
                writer.Write(star.mag);
                writer.Write(star.absMag);
                writer.Write(star.posJ2000.x);
                writer.Write(star.posJ2000.y);
                writer.Write(star.posJ2000.z);
#if !USE_DB_ANGULAR_VALUES
                writer.Write(star.vel.x);
                writer.Write(star.vel.y);
                writer.Write(star.vel.z);
#else
                writer.Write(star.ra);
                writer.Write(star.dec);
                writer.Write(star.dist);
#endif
                writer.Write(star.colorIndexBV);
                writer.Write(star.binMain);
                writer.Write(star.binInd);
                writer.Write(star.mainStar);

                writer.Write(star.idsBins[0]);
                writer.Write(star.idsBins[1]);
                writer.Write(star.binCount);
            }

            // Planets
            writer.Write(pointDict.Values.OfType<Planet>().Count());
            CustomLogger.Log($"[DB-W] scrittura pianeti: {pointDict.Values.OfType<Planet>().Count()}");
            foreach (Planet planet in pointDict.Values.OfType<Planet>())
            {
                writer.Write(planet.id);
                writer.Write(planet.engName);
                writer.Write(planet.descr);
                writer.Write(planet.name);
                writer.Write(planet.absMag);
                writer.Write(planet.colorIndexBV);
                writer.Write(planet.colorIndexVR);
                writer.Write(planet.aJ2000.paramJ2000);
                writer.Write(planet.eJ2000.paramJ2000);
                writer.Write(planet.iJ2000.paramJ2000);
                writer.Write(planet.LJ2000.paramJ2000);
                writer.Write(planet.wJ2000.paramJ2000);
                writer.Write(planet.ΩJ2000.paramJ2000);

                writer.Write(planet.aJ2000.param_dot);
                writer.Write(planet.eJ2000.param_dot);
                writer.Write(planet.iJ2000.param_dot);
                writer.Write(planet.LJ2000.param_dot);
                writer.Write(planet.wJ2000.param_dot);
                writer.Write(planet.ΩJ2000.param_dot);

                writer.Write(planet.addB);
                writer.Write(planet.addC);
                writer.Write(planet.addS);
                writer.Write(planet.addF);
            }

            // Contsellation info
            writer.Write(constellationDict.Count);
            CustomLogger.Log($"[DB-W] scrittura costellazioni: {constellationDict.Count}");
            foreach (var kvp in constellationDict)
            {
                writer.Write(kvp.Value.id);
                writer.Write(kvp.Value.itaName);
                writer.Write(kvp.Value.engName);
                writer.Write(kvp.Value.meaning);
                writer.Write(kvp.Value.hemisphere);
                writer.Write((byte)kvp.Value.type);
                writer.Write(kvp.Value.colorStr);
            }

            // Constellation lines
            writer.Write(linkList.Count);
            CustomLogger.Log($"[DB-W] scrittura linee: {linkList.Count}");
            foreach (var link in linkList)
            {
                writer.Write(link.identifier);
                writer.Write(link.startId);
                writer.Write(link.endId);
            }
        }

        CustomLogger.Log($"File " + datFileName + " generato con successo dai CSV! ({starDict.Count} stelle)");

        return true;
    }

    private void MapHeaderIndices(string[] headerColumns, Dictionary<string, int> targetMap)
    {
        for (uint i = 0; i < headerColumns.Length; i++)
        {
            string columnName = headerColumns[i].Trim().Trim('"'); //delete spaces and " "

            //do not need to perform ToLower, StringComparer.OrdinalIgnoreCase in dictionary handle this
            if (targetMap.ContainsKey(columnName))
            {
                targetMap[columnName] = System.Convert.ToInt32(i);
            }
        }
    }

    //filter string from extensive catalogue
    private bool FilterStar(string[] data, StarCsvIndices starIdx, Dictionary<string, ConstellationInfo> constellationDict)
    {
        //return true if a star is to be excluted
        if (data.Length == 0) return true;

        foreach (var ind in starIdx.indices)
        {
            //star can't have missing values, TBD default
            if (data[ind.Value].Trim() == "") return true;
        }

        //filter by magnitude
        if (float.Parse(data[starIdx.mag], CultureInfo.InvariantCulture) > maxNakedEyeMagnitude) return true;

        //filter by constellation
        //constellationDict is already obfuscated ... 
        if (!constellationDict.ContainsKey(ObfuscateString(data[starIdx.con].ToUpper()))) return true;

        return false;
    }

    private IEnumerator LoadDatabaseRoutine()
    {
#if UNITY_WEBGL //&& !UNITY_EDITOR
        // =========================================================
        // BUILD WEBGL
        // =========================================================

        // UnityWebRequest call for download
        using (UnityWebRequest uwr = UnityWebRequest.Get(datFilePath))
        {
            // wait until ends while getting pointer
            var operation = uwr.SendWebRequest();
            // Finché l'operazione non ha finito, aggiorniamo il progresso frame per frame!
            while (!operation.isDone)
            {
                downloadProgress = uwr.downloadProgress;
                yield return null; // Aspetta il prossimo frame
            }

            downloadProgress = 1f; //safe set

            if (uwr.result != UnityWebRequest.Result.Success)
            {
                CustomLogger.LogError("Errore critico: Impossibile caricare stars.dat - " + uwr.error);
                IsReady = false;
            }
            else
            {
                byte[] rawData = uwr.downloadHandler.data;
                CustomLogger.Log($"[DAT] Downloaded {rawData?.Length ?? 0} bytes, calling LoadFromDat...");
                IsReady = core.LoadFromDat(rawData);
                CustomLogger.Log($"[DAT] LoadFromDat finished, IsReady={IsReady}");
                rawData = null; //clean byte array
            }
        }

        // Unload RAM from not needed assets (.dat)
        yield return Resources.UnloadUnusedAssets();
#else
        // =========================================================
        // BUILD DESKTOP
        // =========================================================
#if UNITY_EDITOR
        // Test loading bar
        float simDelay = 2.0f;
        float myClock = 0f;

        while (myClock < simDelay)
        {
            myClock += Time.deltaTime;
            downloadProgress = myClock / simDelay;

            yield return null; // update a frame
        }
#endif
        downloadProgress = 1f;
        try
        {
            if (!File.Exists(datFilePath))
                yield break;

            byte[] rawData = System.IO.File.ReadAllBytes(datFilePath);
            IsReady = core.LoadFromDat(rawData);
            if (IsReady)
            {
                CatalogSharedData.SetData(pointDict, constellationDict, linkList);
                CustomLogger.Log("DB Read: OK");
            }
            else
                CustomLogger.Log("DB Read: FAIL");

            rawData = null;
        }
        catch (System.Exception e)
        {
            CustomLogger.LogError("Errore lettura locale: " + e.Message);
            IsReady = false;
        }

        yield return null;
#endif
        System.GC.Collect();
    }
}