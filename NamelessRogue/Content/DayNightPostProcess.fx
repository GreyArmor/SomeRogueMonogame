// Day/night post-process: samples the scene buffer and the street-light strength
// buffer, and writes the graded result to the back buffer. Each pixel's light
// strength modulates the phase tint: lit pixels keep more of the scene color,
// dark pixels get the full tint plus a warm lamp glow.

Texture2D SceneTexture;
Texture2D LightTexture;

SamplerState SceneSampler : register(s0) = sampler_state
{
	Filter = Point;
	AddressU = Clamp;
	AddressV = Clamp;
};

SamplerState LightSampler : register(s1) = sampler_state
{
	Filter = Linear;
	AddressU = Clamp;
	AddressV = Clamp;
};

float3 Tint;
float3 Glow;
float3 StreetlightTint;
float StreetlightIntensity;

struct VertexToPixel
{
	float4 Position : POSITION;
	float2 TextureCoordinate : TEXCOORD0;
};

struct PixelToFrame
{
	float4 Color : COLOR0;
};

VertexToPixel FullscreenVertexShader(float3 inPos : POSITION, float2 inTexCoord : TEXCOORD0)
{
	VertexToPixel Output = (VertexToPixel)0;
	Output.Position = float4(inPos, 1.0);
	Output.TextureCoordinate = inTexCoord;
	return Output;
}

PixelToFrame PostProcessPixelShader(VertexToPixel PSIn)
{
	float4 scene = SceneTexture.Sample(SceneSampler, PSIn.TextureCoordinate);
	float light = LightTexture.Sample(LightSampler, PSIn.TextureCoordinate).r;

	// light = 0 -> full tint (night darkening), light = 1 -> no darkening.
	float3 effectiveTint = lerp(float3(1.0, 1.0, 1.0), Tint, 1.0 - light);

	PixelToFrame Output = (PixelToFrame)0;
	Output.Color = float4(
		scene.rgb * effectiveTint + StreetlightTint * light * StreetlightIntensity + Glow,
		scene.a);
	return Output;
}

technique PostProcess
{
	pass Pass0
	{
		VertexShader = compile vs_4_0 FullscreenVertexShader();
		PixelShader = compile ps_4_0 PostProcessPixelShader();
	}
}