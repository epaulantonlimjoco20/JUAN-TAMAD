using System;

namespace AntingAnting
{
    public static class CameraFraming
    {
        public const float ReferenceStageHeight = 10.6f;

        public static (float size,float centerY) Stage(float aspect,float worldHeight,float requiredWidth,
            float paintedBottom,float laneY)
        {
            float height=Math.Max(worldHeight,requiredWidth/aspect);
            float bottom=Math.Min(paintedBottom,laneY-height*.24f);
            return (height*.5f,bottom+height*.5f);
        }
    }
}
