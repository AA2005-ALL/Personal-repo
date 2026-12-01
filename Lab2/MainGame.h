#pragma once
#include <SDL\SDL.h>
#include <GL\glew.h>
#include <vector>
#include "Display.h"
#include "Shader.h"
#include "Camera.h"
#include "Mesh.h"
#include "transform.h"
#include "SkyBox.h"

enum class GameState { PLAY, EXIT };

// Week 9: who builds the matrices. Keys 1 and 2 switch at run time.
enum class DrawMode
{
	CPU_UPDATE = 1,    // the Week 8 baseline: the CPU builds the matrices, SubData uploads them
	COMPUTE_MOVE = 2   // a compute shader moves the objects and builds their matrices. The GPU owns the state
};

// Week 7: per-frame data for every shader. Matches CameraBlock (std140).
struct CameraData
{
	glm::mat4 view;        // offset   0
	glm::mat4 projection;  // offset  64
	glm::vec3 position;    // offset 128
	float pad;             // offset 140
};
static_assert(sizeof(CameraData) == 144, "CameraData does not match std140 CameraBlock");

struct Plane
{
	// unit vector
	glm::vec3 normal = { 0.f, 1.f, 0.f };

	// distance from origin to the nearest point in the plane
	float distance = 0.f;

	Plane() = default; 

	Plane(const glm::vec3& point, const glm::vec3& N)
	{
		normal = glm::normalize(N);
		distance = glm::dot(normal, point);
	}
};

struct Frustum
{
	Plane topFace;
	Plane bottomFace;

	Plane rightFace;
	Plane leftFace;

	Plane farFace;
	Plane nearFace;
};

struct Volume
{
	virtual bool isOnFrustum(const Frustum& camFrustum,
		const Transform& modelTransform) const = 0;
};

//Frustum createFrustumFromCamera(Camera& cam, float aspect, float fovY, float zNear, float zFar)
//{
//	Frustum frustum;
//	const float halfVSide = zFar * tanf(fovY * .5f);
//	const float halfHSide = halfVSide * aspect;
//	const glm::vec3 frontMultFar = zFar * cam.getForward();
//
//	frustum.nearFace = { cam.getPos() + zNear * cam.getForward(), cam.getForward()};
//	frustum.farFace = { cam.getPos() + frontMultFar, -cam.getForward()};
//	frustum.rightFace = { cam.getPos(), glm::normalize(glm::cross(frontMultFar - cam.getRight() * halfHSide, cam.getUp())) };
//	frustum.leftFace = { cam.getPos(), glm::cross(cam.getUp(),frontMultFar + cam.getRight() * halfHSide)};
//	frustum.topFace = { cam.getPos(), glm::cross(cam.getRight(), frontMultFar - cam.getUp() * halfVSide)};
//	frustum.bottomFace = { cam.getPos(), glm::cross(frontMultFar + cam.getUp() * halfVSide, cam.getRight())};
//
//	return frustum;
//}


//struct AABB : public BoundingVolume
//{
//	glm::vec3 center{ 0.f, 0.f, 0.f };
//	glm::vec3 extents{ 0.f, 0.f, 0.f };
//
//	AABB(const glm::vec3& min, const glm::vec3& max)
//		: BoundingVolume{},
//		center{ (max + min) * 0.5f },
//		extents{ max.x - center.x, max.y - center.y, max.z - center.z }
//	{
//	}
//
//	AABB(const glm::vec3& inCenter, float iI, float iJ, float iK)
//		: BoundingVolume{}, center{ inCenter }, extents{ iI, iJ, iK }
//	{
//	}
//};
//
//bool isOnFrustum(const Frustum& camFrustum, const Transform& transform) const final
//{
//	//Get global scale thanks to our transform
//	const glm::vec3 globalCenter{ transform.getModelMatrix() * glm::vec4(center, 1.f) };
//
//	// Scaled orientation
//	const glm::vec3 right = transform.getRight() * extents.x;
//	const glm::vec3 up = transform.getUp() * extents.y;
//	const glm::vec3 forward = transform.getForward() * extents.z;
//
//	const float newIi = std::abs(glm::dot(glm::vec3{ 1.f, 0.f, 0.f }, right)) +
//		std::abs(glm::dot(glm::vec3{ 1.f, 0.f, 0.f }, up)) +
//		std::abs(glm::dot(glm::vec3{ 1.f, 0.f, 0.f }, forward));
//
//	const float newIj = std::abs(glm::dot(glm::vec3{ 0.f, 1.f, 0.f }, right)) +
//		std::abs(glm::dot(glm::vec3{ 0.f, 1.f, 0.f }, up)) +
//		std::abs(glm::dot(glm::vec3{ 0.f, 1.f, 0.f }, forward));
//
//	const float newIk = std::abs(glm::dot(glm::vec3{ 0.f, 0.f, 1.f }, right)) +
//		std::abs(glm::dot(glm::vec3{ 0.f, 0.f, 1.f }, up)) +
//		std::abs(glm::dot(glm::vec3{ 0.f, 0.f, 1.f }, forward));
//
//	//We not need to divise scale because it's based on the half extention of the AABB
//	const AABB globalAABB(globalCenter, newIi, newIj, newIk);
//
//	return (globalAABB.isOnOrForwardPlane(camFrustum.leftFace) &&
//		globalAABB.isOnOrForwardPlane(camFrustum.rightFace) &&
//		globalAABB.isOnOrForwardPlane(camFrustum.topFace) &&
//		globalAABB.isOnOrForwardPlane(camFrustum.bottomFace) &&
//		globalAABB.isOnOrForwardPlane(camFrustum.nearFace) &&
//		globalAABB.isOnOrForwardPlane(camFrustum.farFace));
//};
//
//bool isOnOrForwardPlane(const Plane& plane) const
//{
//	return plane.getSignedDistanceToPlane(center) > -radius;
//}

class MainGame
{
public:
	MainGame();
	~MainGame();

	void run(bool benchmark, int startCount);

private:
	void initSystems();
	void initTerrain(); 
	void dispatchTerrain();
	void drawTerrain();
	void drawWaterMine();
	void drawExplosion();
	float gridExtent();
	void placeCamera();
	void setMode(DrawMode newMode);
	int gridSide();
	void layoutGrid();
	void initGpuBuffers();
	void processInput();
	void gameLoop();
	void drawGame();

	void updateCameraBuffer();
	void updateTransforms();               // mode 1
	void uploadTransforms();               // mode 1
	void dispatchMove();                   // mode 2
	void drawInstanced();

	void beginTimer(GLuint* queries);
	void endTimer();
	double readTimer(GLuint* queries);
	void recordFrameTime();

	Display _gameDisplay;
	GameState _gameState;
	Mesh mesh1;            // ball
	Mesh waterBomb;
	Transform waterBombTransform;
	Camera myCamera;
	Shader instancedShader; // instanced.vert: model[gl_InstanceID] from the SSBO
	Shader moveShader;      // move.comp
	Skybox skybox;
	Shader eMapping;
	Shader geoShader;

	bool benchmark;        // --bench: cycle modes 1 and 2, one timing line each, then exit
	int printsThisMode;
	DrawMode mode;
	int objectCount;

	// vec4 not vec3: std430 pads a vec3 array to 16 bytes a row
	std::vector<glm::vec4> positions;
	std::vector<glm::vec4> velocities;
	std::vector<glm::mat4> transforms;    // mode 1 only

	// the move.comp uniform locations, looked up once
	GLint moveTimeLoc, moveDtLoc, moveCountLoc, moveHalfSideLoc, moveBoxHeightLoc;

	GLuint cameraUBO;      // binding 0
	GLuint modelSSBO;      // binding 2, mat4 per object
	GLuint positionSSBO;   // binding 3, vec4 per object
	GLuint velocitySSBO;   // binding 4, vec4 per object
	unsigned int frameIndex;

	// timing: CPU update, CPU submit, GPU compute, GPU draw, frame
	GLuint computeTimer[2];
	GLuint drawTimer[2];
	Uint64 frameStart;
	double updateMsTotal, submitMsTotal, computeMsTotal, drawMsTotal, frameMsTotal;
	int framesTimed;

	Shader terrainCompShader; // terrain.comp
	Shader terrainDrawShader; // terrain.vert and object.frag
	Mesh terrainMesh; // the flat grid
	GLuint heightTexture; // R32F: written by terrain.comp, sampled by terrain.vert
	GLint terrainTimeLoc;
	Texture explodingTexture;
	Texture eMappingTexture;
	Texture waterFoamTexture;
	Texture waterTexture;
	bool terrainOn; // t key

	float counter;         // seconds since start
	float deltaSeconds;    // last frame length, the dt for move.comp
};
