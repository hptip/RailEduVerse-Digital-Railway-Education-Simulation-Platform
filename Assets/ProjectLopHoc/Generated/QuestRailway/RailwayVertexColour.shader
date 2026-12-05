Shader "UTT/Railway Vertex Colour Matte"
{
 // Đường ray tuyến Yên Tử – Hạ Long, scene Quản lý vòng đời và các đoạn BIM dùng chung shader này (màu theo đỉnh).
 // 05/12/2026: ray (màu đỉnh xám 192) và module SKL dùng chung (tấm 150, khối bê tông 176, kẹp 38, thép 74,
 // mạ kẽm 152, cao su 30, nhựa 50) được tô kiểu PBR giống vật liệu đoạn Thực hành bảo trì: bê tông có vân,
 // thép gỉ, mặt lăn sáng phản chiếu, kẹp/bu lông kim loại, nhận bóng đổ. Mọi màu khác giữ cách tô cũ.
 // Tắt kiểu mới cho một vật liệu: đặt "Ray kiểu mới" = 0. Bản cũ: _to_delete/RailwayVertexColour.shader.bak_20261205.txt
 Properties
 {
  [ToggleUI] _RailLook ("Ray kiểu mới (PBR giống đoạn Thực hành)", Float) = 1
 }
 SubShader
 {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
  Pass
  {
   Tags { "LightMode"="UniversalForward" }
   ZWrite On
   Cull Off
   HLSLPROGRAM
   #pragma vertex Vert
   #pragma fragment Frag
   #pragma multi_compile_instancing
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

   CBUFFER_START(UnityPerMaterial)
   float _RailLook;
   CBUFFER_END

   struct Attributes { float4 positionOS:POSITION; float3 normalOS:NORMAL; half4 color:COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
   struct Varyings
   {
    float4 positionCS:SV_POSITION;
    half3 color:TEXCOORD0;
    float3 positionWS:TEXCOORD1;
    half3 normalWS:TEXCOORD2;
    half2 rail:TEXCOORD3;      // x: loại bề mặt (0 cũ, 1 ray, 2 tấm, 3 khối bê tông, 4 kẹp, 5 thép, 6 mạ kẽm, 7 cao su, 8 nhựa); y: mặt lăn
    UNITY_VERTEX_OUTPUT_STEREO
   };

   half Is(half3 c, half3 t) { half3 d = abs(c - t); return step(max(d.x, max(d.y, d.z)), 1.5); }

   Varyings Vert(Attributes input)
   {
    Varyings output; UNITY_SETUP_INSTANCE_ID(input); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
    output.positionCS=TransformObjectToHClip(input.positionOS.xyz);
    output.positionWS=TransformObjectToWorld(input.positionOS.xyz);
    float3 normalWS=TransformObjectToWorldNormal(input.normalOS);
    output.normalWS=normalWS;
    Light light=GetMainLight();
    half3 diffuse=max(SampleSH(normalWS),half3(0.22,0.22,0.22))+light.color*saturate(dot(normalWS,light.direction))*0.6;
    output.color=input.color.rgb*diffuse;

    half3 c=input.color.rgb*255.0;
    half on=step(0.5,_RailLook);
    half isRail=Is(c,half3(192,192,192))*step(0.335,input.positionOS.y);
    half kind=isRail*1
        +Is(c,half3(150,150,145))*2+Is(c,half3(176,175,168))*3+Is(c,half3(38,39,42))*4
        +Is(c,half3(74,74,77))*5+Is(c,half3(152,154,158))*6+Is(c,half3(30,30,32))*7+Is(c,half3(50,50,54))*8;
    half isHead=isRail*step(0.503,input.positionOS.y)*step(0.6,normalWS.y);
    output.rail=half2(kind*on,isHead);
    return output;
   }

   float Hash(float3 p)
   {
    p=frac(p*0.3183099+0.1); p*=17.0;
    return frac(p.x*p.y*p.z*(p.x+p.y+p.z));
   }

   float ValueNoise(float3 x)
   {
    float3 i=floor(x); float3 f=frac(x); f=f*f*(3.0-2.0*f);
    return lerp(lerp(lerp(Hash(i),Hash(i+float3(1,0,0)),f.x),lerp(Hash(i+float3(0,1,0)),Hash(i+float3(1,1,0)),f.x),f.y),
                lerp(lerp(Hash(i+float3(0,0,1)),Hash(i+float3(1,0,1)),f.x),lerp(Hash(i+float3(0,1,1)),Hash(i+float3(1,1,1)),f.x),f.y),f.z);
   }

   // Vân nhiều tầng (0..1), giống texture nhiễu của đoạn Thực hành.
   float Fbm(float3 p)
   {
    return ValueNoise(p)*0.5+ValueNoise(p*2.03)*0.25+ValueNoise(p*4.11)*0.15+ValueNoise(p*8.3)*0.1;
   }

   half4 Frag(Varyings input):SV_Target
   {
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    int kind=(int)round(input.rail.x);
    if(kind<=0) return half4(input.color,1);

    float3 P=input.positionWS;
    float3 N=normalize(input.normalWS);
    float3 V=normalize(GetCameraPositionWS()-P);
    if(dot(N,V)<0) N=-N; // mặt hai phía

    half3 albedo; half metallic=0; half smooth=0.2;
    if(kind==1)
    {
     float n=Fbm(P*5.0);
     half3 rust=half3(0.36,0.22,0.15)*(1.0+(n-0.5)*0.7);
     half head=saturate(input.rail.y*1.5);
     albedo=lerp(rust,half3(0.78,0.78,0.8),head);
     metallic=lerp(0.55,0.95,head); smooth=lerp(0.3,0.82,head);
    }
    else if(kind==2||kind==3)
    {
     float n=Fbm(P*(kind==2?1.6:4.8));
     half3 baseC=kind==2?half3(0.55,0.55,0.53):half3(0.62,0.61,0.58);
     half k=1.0+(n-0.5)*2.0*(kind==2?0.22:0.18);
     half sp=step(0.93,ValueNoise(P*60.0));
     albedo=baseC*k*lerp(1.0,0.8,sp);
     smooth=kind==2?0.14:0.18;
    }
    else if(kind==4){ albedo=half3(0.12,0.12,0.13); metallic=0.7; smooth=0.48; }
    else if(kind==5){ albedo=half3(0.27,0.27,0.28); metallic=0.8; smooth=0.38; }
    else if(kind==6){ albedo=half3(0.58,0.59,0.6); metallic=0.85; smooth=0.42; }
    else if(kind==7){ albedo=half3(0.06,0.06,0.065); smooth=0.28; }
    else { albedo=half3(0.17,0.17,0.18); smooth=0.4; }

    // Chiếu sáng tự tính từ đèn chính toàn cục + trời/đất: dùng được cho cả vẽ instancing
    // (không dựa vào dữ liệu ánh sáng theo từng đối tượng).
    albedo=SRGBToLinear(albedo); // màu lấy theo vật liệu đoạn Thực hành (giá trị sRGB)
    float3 L=normalize(_MainLightPosition.xyz);
    half3 Lc=_MainLightColor.rgb;
    half ndl=saturate(dot(N,L));
    half3 sky=half3(0.52,0.60,0.74), horizon=half3(0.62,0.64,0.66), ground=half3(0.24,0.23,0.20);
    half3 amb=N.y>=0?lerp(horizon,sky,N.y):lerp(horizon,ground,-N.y);
    amb*=0.9;
    half3 F0=lerp(half3(0.04,0.04,0.04),albedo,metallic);
    half3 diff=albedo*(1-metallic)*(amb+Lc*ndl);
    float3 H=normalize(L+V);
    float p=exp2(10.0*smooth+1.0);
    half3 spec=F0*Lc*ndl*pow(saturate(dot(N,H)),p)*(p+2.0)/8.0;
    float3 R=reflect(-V,N);
    half3 env=R.y>=0?lerp(horizon,sky*1.1,saturate(R.y)):lerp(horizon,ground,saturate(-R.y));
    half fres=pow(1.0-saturate(dot(N,V)),5.0);
    half3 refl=env*lerp(F0,half3(1,1,1),fres)*smooth*smooth;
    half3 col=diff+spec+refl;
    return half4(col.rgb,1);
   }
   ENDHLSL
  }
 }
}
