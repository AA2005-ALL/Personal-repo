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
uniform vec3 viewPos; 

void main()
{
    //Standard normal and water colour
	vec3 N = normalize(worldNormal);
	vec3 waterColour = vec3(0.0, 0.35, 0.65);

    vec3 waterTextureColour = texture(waterTexture, texCoord).rgb;
    vec3 waterFoamTextureColour = texture(waterFoamTexture, texCoord).rgb;

    //Smoothly interpolates between water and foam so that the foam blends in seamlessly 
    float foamAmount = smoothstep(-7.0, -4.0, worldPos.y);

    //Specular lighting 
    vec3 viewDir = normalize(viewPos - worldPos);
    vec3 reflectDir = reflect(-LIGHT_DIR, N);  
    float spec = pow(max(dot(viewDir, reflectDir), 0.0), SHININESS);
    vec3 specular = SPECULAR * spec;

    //Carries out fresnal schlick equation
    float fresnel = pow(1.0 - max(dot(viewDir, N), 0.0), 5.0);

    vec3 combinedTexture = mix(waterTextureColour, waterFoamTextureColour, foamAmount);
    
    //Adds specular lighting with fresnel schlick approximation 
    combinedTexture += specular * (0.2 + fresnel);

	FragColour = vec4(combinedTexture, 1.0);
}
