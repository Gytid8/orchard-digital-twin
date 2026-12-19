Shader "Hidden/Orchard/TreePick"
{
    SubShader
    {
        Pass
        {
            ZWrite On
            ZTest LEqual
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            float _OrchardPickId;
            float4 vert(float4 vertex : POSITION) : SV_POSITION
            {
                return UnityObjectToClipPos(vertex);
            }
            float4 frag() : SV_Target { return float4(_OrchardPickId, 0, 0, 1); }
            ENDCG
        }
    }
}
