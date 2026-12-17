using UnityEngine;

namespace AntingAnting
{
    // The reference painting is 1200 x 600 here. Every point is a foot position on the road.
    // The third coordinate is usable half-width after allowing for Juan's feet.
    internal static class IslandRoads
    {
        sealed class Road
        {
            public readonly int openRegions;
            public readonly bool volcano;
            public readonly Vector3[] points;
            public Road(int openRegions,bool volcano,params Vector3[] points)
            {this.openRegions=openRegions;this.volcano=volcano;this.points=points;}
        }
        static readonly Road[] paths = {
            new Road(1,false,P(125,518,9),P(130,500,8),P(129,480,7),P(110,459,6),P(85,438,6),
                P(58,413,6),P(52,395,6),P(58,375,6),P(69,350,6),P(67,332,6),P(60,311,6),
                P(64,295,6),P(82,273,6),P(91,254,6),P(83,241,6),P(66,224,6),
                P(63,210,6),P(72,187,6),P(83,176,5),P(94,173,4),P(103,171,4)),
            new Road(2,false,P(103,171,4),P(112,169,4),P(120,165,3),P(126,162,3),P(139,161,3),
                P(148,166,4),P(163,184,5),P(178,196,6),
                P(205,209,6),P(233,219,6),P(254,231,6),P(266,251,5),P(271,274,6),P(281,290,6),
                P(305,307,6),P(321,327,6),P(333,353,5),P(345,365,4),P(356,375,4),
                P(366,381,4),P(375,388,4),P(386,395,4),P(400,401,4),P(420,405,3),P(431,409,3),P(445,408,3)),
            new Road(3,false,P(445,408,3),P(455,411,4),P(472,408,6),P(504,401,8),P(539,385,8),P(564,362,8),
                P(594,342,8),P(621,323,8),P(632,305,7),P(628,285,8),P(608,266,8),
                P(594,242,8),P(578,220,8),P(554,203,8),P(528,185,8),P(501,170,7),
                P(499,157,6),P(516,149,6),P(554,149,5),P(579,150,5),P(597,141,5),P(613,123,8)),
            new Road(4,true,P(836,367,5),P(867,367,5),P(895,372,5),P(912,368,5),P(925,352,5),
                P(950,347,5),P(967,337,5),P(967,330,5),P(950,321,6),P(917,313,6),P(895,301,6),
                P(889,289,5),P(903,279,6),P(932,268,6),P(948,255,5),P(954,238,5),
                P(971,219,5),P(971,204,5),P(965,194,5),P(980,181,6),P(993,172,7)),
            new Road(4,false,P(613,123,6),P(613,110,5)),
            // Optional painted lanes and clearings beside the story route.
            new Road(1,false,P(125,518,8),P(141,529,6),P(153,538,4),P(161,543,3),P(173,545,3),
                P(183,548,4),P(207,551,4),P(233,551,3),P(248,550,2),P(262,552,3),
                P(280,552,3),P(290,551,3),P(303,550,3),P(316,549,2)),
            new Road(2,false,P(445,408,3),P(441,416,5),P(437,426,5),P(427,439,4)),
            new Road(3,false,P(613,123,6),P(612,112,5),P(602,106,4),P(602,98,3),P(614,98,4),P(621,105,3)),
            new Road(4,true,P(993,172,6),P(982,167,4),P(971,174,4),P(961,183,4),P(954,190,4)),
            new Road(4,true,P(836,367,5),P(830,364,3),P(830,357,3))
        };
        // Keep the three seeded site choices per region for existing campaign files.
        static readonly Vector2[,] sites = {
            {P(207,551,0),P(58,413,0),P(91,254,0)},
            {P(178,196,0),P(281,290,0),P(386,395,0)},
            {P(539,385,0),P(632,305,0),P(516,149,0)},
            {P(912,368,0),P(889,289,0),P(971,219,0)}
        };
        static readonly string[,] hints={
            {"Below the village roofs","West of the stilt house","Bend below the fruit tree"},
            {"East of the fruit tree","Beyond the boulders","By the forest arch"},
            {"East of the forest gate","Far eastern forest bend","West of the river dock"},
            {"East of the island pier","Inside the lava hairpin","Above the volcanic rocks"}
        };
        public static string Hint(int region,string site)=>hints[region,site[site.Length-1]-'1'];

        static Vector3 P(float x,float y,float radius) => new Vector3((x-600)*.02f,(300-y)*.02f,radius*.02f);
        public static Vector2 KeyPosition(int region,string site)
        {
            int variant=site[site.Length-1]-'1';
            return sites[region,variant];
        }

        public static Vector2 Constrain(Vector2 point,int openRegions,bool island,out float distance,float widthScale=1)
        {
            Vector2 best=Vector2.zero;
            distance=float.PositiveInfinity;
            foreach(var road in paths)
            {
                if(openRegions<road.openRegions || island!=road.volcano)continue;
                var path=road.points;
                for(int j=1;j<path.Length;j++)
                {
                    Vector2 a=path[j-1], b=path[j], span=b-a;
                    float t=Mathf.Clamp01(Vector2.Dot(point-a,span)/span.sqrMagnitude);
                    Vector2 center=a+t*span, offset=point-center;
                    float radius=Mathf.Lerp(path[j-1].z,path[j].z,t)*widthScale;
                    Vector2 candidate=center+Vector2.ClampMagnitude(offset,radius);
                    float gap=(candidate-point).sqrMagnitude;
                    if(gap>=distance)continue;
                    best=candidate;distance=gap;
                    if(gap==0)return point;
                }
            }
            return best;
        }
    }
}
