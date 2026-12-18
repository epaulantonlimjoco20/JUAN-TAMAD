using System.Collections.Generic;
using UnityEngine;

namespace AntingAnting
{
    // Sample only the painted silhouettes that border a road. Their bases supply the
    // depth boundary for Juan's feet, independently of the height of his hat.
    public sealed class IslandDepth : MonoBehaviour
    {
        readonly List<SpriteRenderer> layers=new List<SpriteRenderer>();
        readonly List<Sprite> crops=new List<Sprite>();
        readonly List<float> bases=new List<float>();
        SpriteRenderer painting;
        Material forestPainting;
        readonly List<PolygonCollider2D> solids=new List<PolygonCollider2D>();

        public void Build(SpriteRenderer source)
        {
            painting=source;
            // Footprints are smaller than the canopies and roofs above them.
            Solid("Fruit tree roots",75,158,87,149,91,133,99,132,103,149,113,155,103,159,87,161);
            Solid("Stilt hut posts",42,477,91,468,103,477,103,494,88,506,51,509,41,499);
            Solid("Western house posts",82,389,167,378,170,397,155,409,101,419,82,411);
            Solid("Orchard house posts",96,312,144,304,144,326,104,339,98,333);
            Solid("Bayan house foundations",159,498,247,493,255,507,247,530,169,538,158,526);
            Solid("Southern stilt house posts",306,517,368,512,369,529,356,536,322,538,304,532);
            Solid("Bayan boulders",171,221,202,220,239,238,253,261,260,282,245,285,211,262,185,248);
            Solid("Forest trunk",433,285,453,268,485,265,512,288,537,316,518,324,483,310,455,311,425,327,400,321);
            // The forest arch and roots are part of the scenery above the road.
            Solid("Forest entrance roots",368,365,383,349,416,324,450,322,474,333,496,356,
                510,381,505,389,486,377,474,384,456,390,441,392,421,397,406,393,395,389,384,384,374,379);
            Solid("Orchard ridge roots",84,204,88,197,101,188,115,182,128,182,137,195,147,211,125,210,106,201,95,205);
            Solid("Coastal rocks beside the bayan",157,556,178,552,201,556,235,557,260,553,284,553,318,551,333,555,
                326,566,295,571,251,570,210,571,170,570);
            Solid("Volcanic rocks",917,289,944,278,965,276,975,281,965,300,946,305,919,298);

            // The trail passes in front of the canopy on the east side of the trunk.
            Layer("Fruit tree",151, 45,104,52,85,69,70,81,56,106,53,135,62,155,85,161,102,
                148,122,128,133,107,131,100,150,110,157,85,158,91,145,91,119,68,125,53,116);
            Layer("Village hut",504, 29,467,44,450,61,441,97,439,114,456,103,465,101,484,
                94,492,94,501,87,500,86,490,58,491,54,504,48,502,48,485,37,478,37,467);
            Layer("Western stilt house",419, 74,383,90,365,151,354,177,366,187,377,172,378,
                175,399,161,405,160,416,153,416,152,405,113,410,100,420,93,417,96,408,81,406,83,385);
            Layer("Orchard hut",339, 86,311,100,294,126,289,143,291,152,303,145,305,
                145,324,139,326,138,334,130,335,130,328,105,332,101,341,97,338,99,327,93,325,94,311);
            Layer("Bayan roof",538, 146,488,173,466,191,456,238,455,258,468,270,485,255,485,
                255,515,244,521,243,534,232,535,230,521,181,517,177,538,168,536,167,515,154,512,157,490);
            Layer("Southern stilt house",539, 294,508,307,490,322,481,340,484,359,485,377,501,
                370,506,370,530,359,535,355,540,350,540,350,534,326,534,318,543,310,543,315,532,304,531,305,510);
        }

        public void OpenForestTrail(int mapState)
        {
            // The transparent road and the map share normalized coordinates but have
            // different source resolutions. Draw them in one pass on the island itself.
            forestPainting=new Material(painting.sharedMaterial);
            forestPainting.SetTexture("_ForestTrail",Illustrations.Texture("Maps/cleared_trail_"+mapState));
            forestPainting.EnableKeyword("FOREST_TRAIL");
            painting.sharedMaterial=forestPainting;
        }

        public Transform CreateBanca(Vector2 dockedPosition,int mapState)
        {
            // The repaired berth is registered to the original painting in source pixels.
            string berth="Boat/VolcanoBerth"+mapState;
            Vector2 pixels=Illustrations.Flat(berth).rect.size;
            var texture=painting.sprite.texture;
            var bounds=painting.bounds;
            var pixelSize=new Vector2(bounds.size.x/texture.width,bounds.size.y/texture.height);
            var center=new Vector2(bounds.min.x+(1097+pixels.x*.5f)*pixelSize.x,
                bounds.max.y-(529+pixels.y*.5f)*pixelSize.y);
            var water=Illustrations.Place(transform,berth,Vector2.zero,Vector2.Scale(pixels,pixelSize),1);
            water.gameObject.name="Volcano berth water";
            water.sharedMaterial=Illustrations.Scenery;
            water.transform.position=center;

            var banca=Illustrations.Place(transform,"Boat/OverworldBanca",Vector2.zero,new Vector2(1.32f,.67f),5);
            banca.gameObject.name="Overworld banca";
            banca.transform.position=dockedPosition;
            return banca.transform;
        }

        void Solid(string label,params int[] outline)
        {
            var obj=new GameObject(label);
            obj.transform.SetParent(transform,false);
            var shape=obj.AddComponent<PolygonCollider2D>();
            var pts=new Vector2[outline.Length/2];
            for(int i=0;i<pts.Length;i++)pts[i]=new Vector2((outline[2*i]-600)*.02f,(300-outline[2*i+1])*.02f);
            shape.points=pts;solids.Add(shape);
        }

        public bool BlocksFeet(Vector2 foot)
        {
            foreach(var solid in solids)
                if(solid.bounds.Contains(new Vector3(foot.x,foot.y,solid.bounds.center.z)) && solid.OverlapPoint(foot))return true;
            return false;
        }

        void Layer(string label,float baseY,params int[] outline)
        {
            layers.Add(Crop(label,7,outline));
            bases.Add((300-baseY)*.02f);
        }

        SpriteRenderer Crop(string label,int order,params int[] outline)
        {
            var tex=painting.sprite.texture;
            Vector2 ratio=new Vector2(tex.width/1200f,tex.height/600f);
            int count=outline.Length/2;
            var points=new Vector2[count];
            Vector2 min=new Vector2(tex.width,tex.height),max=Vector2.zero;
            for(int i=0;i<count;i++)
            {
                points[i]=new Vector2(outline[2*i]*ratio.x,(600-outline[2*i+1])*ratio.y);
                min=Vector2.Min(min,points[i]);max=Vector2.Max(max,points[i]);
            }
            min=new Vector2(Mathf.Floor(min.x),Mathf.Floor(min.y));
            max=new Vector2(Mathf.Ceil(max.x),Mathf.Ceil(max.y));
            for(int i=0;i<count;i++)points[i]-=min;
            var sprite=Sprite.Create(tex,new Rect(min,max-min),Vector2.zero,tex.width/24f,0,SpriteMeshType.FullRect);
            var indices=new List<int>();
            for(int i=0;i<count;i++)indices.Add(i);
            float signedArea=0;
            for(int i=0;i<count;i++)signedArea+=Cross(points[i],points[(i+1)%count]);
            if(signedArea<0)indices.Reverse();
            var triangles=new List<ushort>();
            while(indices.Count>2)
            {
                bool clipped=false;
                for(int j=0;j<indices.Count;j++)
                {
                    int a=indices[(j+indices.Count-1)%indices.Count],b=indices[j],c=indices[(j+1)%indices.Count];
                    if(Cross(points[b]-points[a],points[c]-points[a])<=0)continue;
                    bool occupied=false;
                    foreach(int k in indices)
                    {
                        if(k==a || k==b || k==c)continue;
                        var p=points[k];
                        if(Cross(points[b]-points[a],p-points[a])>=0 && Cross(points[c]-points[b],p-points[b])>=0 &&
                           Cross(points[a]-points[c],p-points[c])>=0){occupied=true;break;}
                    }
                    if(occupied)continue;
                    triangles.Add((ushort)c);triangles.Add((ushort)b);triangles.Add((ushort)a);
                    indices.RemoveAt(j);clipped=true;break;
                }
                if(!clipped)throw new System.InvalidOperationException("Invalid map silhouette: "+label);
            }
            sprite.OverrideGeometry(points,triangles.ToArray());
            var layer=Illustrations.Renderer(transform,label,order);
            crops.Add(sprite);layer.sprite=sprite;
            layer.sharedMaterial=painting.sharedMaterial;
            layer.transform.position=painting.bounds.min+(Vector3)(min*(24f/tex.width));
            return layer;
        }

        static float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;

        public void Sort(float footY)
        {
            for(int i=0;i<layers.Count;i++)layers[i].enabled=footY>bases[i];
        }

        void OnDestroy()
        {
            if(forestPainting)Destroy(forestPainting);
            foreach(var crop in crops)if(crop)Destroy(crop);
        }
    }
}
