Shader "SmartCity/GallerySensorDepth"
{
    Properties { _SmartCitySurface ("Surface class", Float) = 0 _SmartCityInstance ("Instance", Float) = 0 }
    CGINCLUDE
    #include "UnityCG.cginc"

    float _SmartCitySurface, _SmartCityInstance;
    struct Sample { float4 position : SV_POSITION; float depth : TEXCOORD0; };

    Sample Vert(appdata_base vertex)
    {
        Sample output;
        output.position = UnityObjectToClipPos(vertex.vertex);
        output.depth = -UnityObjectToViewPos(vertex.vertex).z;
        return output;
    }

    float4 Frag(Sample input) : SV_Target
    {
        return float4(input.depth, _SmartCitySurface, _SmartCityInstance, 1);
    }

    float4 Glazing(Sample input) : SV_Target
    {
        if (_SmartCitySurface != 6) discard;
        return Frag(input);
    }
    ENDCG
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            ENDCG
        }
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" }
        Pass
        {
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Glazing
            ENDCG
        }
    }
    Fallback Off
}
