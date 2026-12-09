#version 450

// Shared by object.vert and instanced.vert. One directional light and a
// colour taken from the world position, so every copy is tinted differently
// without any per-object data reaching the fragment shader.
in vec3 worldPos;
in vec3 worldNormal;
in vec2 texCoord;

out vec4 FragColour;

const vec3 LIGHT_DIR = normalize(vec3(0.4, 1.0, 0.3));
const vec3 SPECULAR = vec3(1.0);
const float AMBIENT = 0.15;
const float SHININESS = 128.0;

uniform sampler2D waterTexture; 
uniform sampler2D waterFoamTexture;
uniform samplerCube skybox;
uniform vec3 viewPos; 

void main()
{
    //Standard normal and water colour
	vec3 N = normalize(worldNormal);
	vec3 waterColour = vec3(0.0, 0.35, 0.65);

    //Intentionally very small amount
    vec2 distortAmount = worldNormal.xz * 0.02; 

    //Distorts the waterTexture in a way that it appears to move with the terrain
    vec2 waterUV = texCoord + distortAmount;

    //Combines water and foam with the distorted normal UV
    vec3 waterTextureColour = texture(waterTexture, waterUV).rgb;
    vec3 waterFoamTextureColour = texture(waterFoamTexture, waterUV).rgb;

    //Smoothly interpolates between water and foam so that the foam blends in seamlessly 
    float foamAmount = smoothstep(-7.0, -4.0, worldPos.y);

    //Specular lighting, reflection, and refraction
    vec3 viewDir = normalize(viewPos - worldPos);
    vec3 reflectDir = reflect(-viewDir, N);  
    vec3 reflection = texture(skybox, reflectDir).rgb;
    vec3 refractDir = refract(-viewDir, N, 0.75);
    vec3 refraction = texture(skybox, refractDir).rgb;
    float spec = pow(max(dot(viewDir, reflectDir), 0.0), SHININESS);
    vec3 specular = SPECULAR * spec;

    //Carries out fresnal schlick equation
    float fresnel = pow(1.0 - max(dot(viewDir, N), 0.0), 5.0);

    vec3 environmentalLight = mix(refraction, reflection, fresnel);
    
    vec3 baseWaterTexture = mix(waterTextureColour, waterFoamTextureColour, foamAmount); 
    vec3 combinedTexture = mix(baseWaterTexture, environmentalLight, fresnel);

    //applies specular lighting to our texture and amplifies it with fresnel
    combinedTexture += specular * (0.2 + fresnel);

	FragColour = vec4(combinedTexture, 1.0);
}
