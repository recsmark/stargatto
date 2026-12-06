using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class ColorCalculator
{
    // Colors
    private class ColorTable
    {
        public struct bvColor
        {
            public float bv;
            public Color color;

            public bvColor(float bvInd, int red, int green, int blue, int alpha = 255)
            {
                bv = bvInd;
                color = new Color(red / 255f, green / 255f, blue / 255f, alpha / 255f);
            }

            public bvColor(float bvInd, float red, float green, float blue, float alpha = 1f)
            {
                bv = bvInd;
                color = new Color(red, green, blue, alpha);
            }
        }

        public bvColor[] wikiBvColors = new bvColor[]
        {
            //WIKIPEDIA COLOR TABLE
            //from BV Index like https://en.wikipedia.org/wiki/Color_index
            new bvColor(-0.33f, 148, 182, 255),
            new bvColor(-0.30f, 153, 185, 255),
            new bvColor(-0.02f, 201, 217, 255),
            new bvColor( 0.30f, 236, 238, 255),
            new bvColor( 0.58f, 255, 242, 238),
            new bvColor( 0.81f, 255, 231, 210),
            new bvColor( 1.40f, 255, 204, 152)
        };

        // Color Stellarium have poor reds ...
        // https://www.celestialprogramming.com/articles/starColors/starColors.html
        // https://www.celestialprogramming.com/articles/starColors/ColorStellarium.js

        //another color table by AI
        public bvColor[] aiBvColors = new bvColor[]
        {
            new bvColor( -0.2f, 0.6f, 0.7f, 1.0f),
            new bvColor(  0.1f, 0.8f, 0.9f, 1.0f),
            new bvColor(  0.5f, 1.0f, 1.0f, 1.0f),
            new bvColor(  0.9f, 1.0f, 1.0f, 0.8f),
            new bvColor(  1.4f, 1.0f, 0.8f, 0.4f),
            new bvColor(  2.0f, 1.0f, 0.5f, 0.5f)
        };

        public Color bvToColorByTable(float bvIndex, bvColor[] colorTable)
        {
            //DECIDE which colortable to use
            for (int ind = 0; ind < colorTable.Length; ind++)
            {
                if (colorTable[ind].bv >= bvIndex)
                    return colorTable[ind].color;
            }
            //safe exit
            return colorTable.Last().color;
        }
    }

    public class ColorHelland
    {
        //https://www.celestialprogramming.com/articles/starColors/ColorHelland.js

        //Greg Miller (gmiller@gregmiller.net) 2025
        //Released as public domain
        //www.celestialprogramming.com

        /*
        Based on algorithm by Tanner Helland
        https://tannerhelland.com/2012/09/18/convert-temperature-rgb-algorithm-code.html
        */

        //Revised in C#for this project
        private float bvToTemperature(float bv)
        {
            // Convert B-V color index to an approximate temperature (Kelvin)
            return 4600f * ((1f / (0.92f * bv + 1.7f)) + (1f / (0.92f * bv + 0.62f)));
        }

        private void temperatureToRGB(float temp, float[] retArray)
        {
            // Convert temperature (Kelvin) to an approximate RGB color
            double newTemp = temp / 100.0f;
            double r, g, b;

            // Red
            if (newTemp <= 66f)
            {
                r = 255f;
            }
            else
            {
                r = 329.698727446f * (Math.Pow(newTemp - 60f, -0.1332047592f));
                r = Math.Clamp(r, 0f, 255f);
            }

            // Green
            if (newTemp <= 66f)
            {
                g = 99.4708025861f * Math.Log(newTemp) - 161.1195681661f;
            }
            else
            {
                g = 288.1221695283f * Math.Pow(newTemp - 60f, -0.0755148492f);
            }
            g = Math.Clamp(g, 0f, 255f);

            // Blue
            if (newTemp >= 66f)
            {
                b = 255f;
            }
            else if (newTemp <= 19f)
            {
                b = 0f;
            }
            else
            {
                b = 138.5177312231f * Math.Log(newTemp - 10f) - 305.0447927307f;
                b = Math.Clamp(b, 0f, 255f);
            }

            retArray[0] = (float)Math.Round(r);
            retArray[1] = (float)Math.Round(g);
            retArray[2] = (float)Math.Round(b);
        }

        private void bvToRGB(float bv, float[] retArray)
        {
            // Convert a B-V color index to an RGB color
            float temp = bvToTemperature(bv);
            temperatureToRGB(temp, retArray);
        }

        public Color bv2rgb(float bv)
        {
            float scale = 255f;
            float[] retArray = new float[3];
            bvToRGB(bv, retArray);
            Color color = new Color(retArray[0] / scale, retArray[1] / scale, retArray[2] / scale);
            return color;
        }
    }

    public class PhasePolynomial
    {
        // Coefficients: [c0, c1, c2, c3, c4, c5, c6]
        // P(a) = c0 + c1*a + c2*a^2 + ... + c6*a^6
        private readonly double[] coeffs;
        private readonly double minAlpha;
        private readonly double maxAlpha;

        public PhasePolynomial(double[] coeffs, double minAlpha = 0.0, double maxAlpha = 180.0)
        {
            this.coeffs = coeffs;
            this.minAlpha = minAlpha;
            this.maxAlpha = maxAlpha;
        }

        public double Evaluate(double alpha, bool clamp = true)
        {
            double a = clamp ? Math.Clamp(alpha, minAlpha, maxAlpha) : alpha;

            double result = 0.0;
            for (int i = coeffs.Length - 1; i >= 0; i--)
            {
                result = result * a + coeffs[i];
            }
            return result;
        }
    }

    public class PlanetColor
    {
        // White point for Sun,Johnson photometric system (Mallama et al. 2017)
        private const double SunBV = 0.65;
        private const double SunVR = 0.54;

        // Convert (B-V, V-R) in un RGB color space in Unity.
        public static Color EvalColorIndices(double bv, double vr)
        {
            const double sFactor = 2.0; //saturation factor > 1 to enhance colors (e.g. Mars red)
            // Exceeding values with respect to Sun
            double dBV = (bv - SunBV) * sFactor;
            double dVR = (vr - SunVR) * sFactor;

            double r = Math.Pow(10.0, 0.4 * dVR);
            double g = 1.0;
            double b = Math.Pow(10.0, -0.4 * dBV);

            // Normalizing on the greater values
            double max = Math.Max(r, Math.Max(g, b));
             Color linearColor = new Color((float)(r / max), (float)(g / max), (float)(b / max), 1f);
#if UNITY_5_3_OR_NEWER
            // QualitySettings.activeColorSpace is in Player Settings
            return QualitySettings.activeColorSpace == ColorSpace.Gamma ? linearColor.gamma : linearColor;
#else
            return linearColor;
#endif

        }

        public Color bv2rgb(float bv, float vr)
        {
            return EvalColorIndices(bv, vr);
        }
    }
}
