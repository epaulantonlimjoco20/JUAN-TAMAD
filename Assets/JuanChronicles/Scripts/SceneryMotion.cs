using UnityEngine;

namespace AntingAnting
{
    // Ambient layers move across the painted plate while the walkable scenery stays registered to the level.
    public sealed class SceneryMotion
    {
        static Sprite haze;
        readonly Camera view;
        readonly SpriteRenderer[] clouds=new SpriteRenderer[5];
        readonly Color tone;
        float time;

        public SceneryMotion(Camera camera,Transform parent,Color color)
        {
            view=camera;tone=color;
            if(!haze)haze=MakeHaze();
            for(int i=0;i<clouds.Length;i++)
            {
                clouds[i]=Illustrations.Renderer(parent,"Drifting haze",-16);
                clouds[i].sprite=haze;
            }
        }

        public void Tick(float dt,bool reducedMotion)
        {
            if(!reducedMotion)time+=dt;
            float height=view.orthographicSize*2;
            for(int i=0;i<clouds.Length;i++)
            {
                var cloud=clouds[i];
                cloud.enabled=!reducedMotion;
                if(reducedMotion)continue;
                float phase=Mathf.Repeat(.17f+i*.36f+time*(.031f+i*.004f)-view.transform.position.x*.012f,1.55f);
                float x=phase-.28f,y=.66f+(i%3)*.105f;
                float fade=Mathf.Clamp01(phase/.22f)*Mathf.Clamp01((1.55f-phase)/.22f);
                cloud.transform.position=view.ViewportToWorldPoint(new Vector3(x,y,10));
                cloud.transform.localScale=new Vector3(height*(.90f+(i%3)*.16f),height*.28f,1);
                cloud.color=new Color(tone.r,tone.g,tone.b,tone.a*fade);
            }
        }

        static Sprite MakeHaze()
        {
            const int width=128,height=40;
            var texture=new Texture2D(width,height,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color32[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)
            {
                float u=(x+.5f)/width,v=(y+.5f)/height;
                float a=Mathf.Max(Lobe(u,v,.25f,.46f,.25f,.35f),Lobe(u,v,.53f,.52f,.34f,.46f));
                a=Mathf.Max(a,Lobe(u,v,.74f,.40f,.25f,.26f));
                pixels[y*width+x]=new Color32(255,255,255,(byte)(a*a*255));
            }
            texture.SetPixels32(pixels);texture.Apply(false,true);
            return Sprite.Create(texture,new Rect(0,0,width,height),Vector2.one*.5f,100,0,SpriteMeshType.FullRect);
        }

        static float Lobe(float u,float v,float x,float y,float w,float h)
        {
            float dx=(u-x)/w,dy=(v-y)/h;
            return Mathf.Clamp01(1-dx*dx-dy*dy);
        }
    }
}
