#include "MainGame.h"
#include "Camera.h"
#include <iostream>
#include <cmath>

static const int START_OBJECT_COUNT = 2;
static const float GRID_SPACING = 2.0f;
static const int FRAMES_PER_TIMING_PRINT = 60;

static const GLuint CAMERA_BINDING = 0;
static const GLuint MODEL_BINDING = 2;
static const GLuint POSITION_BINDING = 3;      // "binding = 3" in move.comp
static const GLuint VELOCITY_BINDING = 4;      // "binding = 4" in move.comp

static const int LOCAL_SIZE = 64;              // invocations per workgroup, local_size_x in move.comp

// camera backs off with the grid. 200 units gives the Week 8 position (0, 70, -150)
static const float MIN_CAMERA_EXTENT = 200.0f;
static const float CAMERA_HEIGHT_PER_EXTENT = 0.35f;
static const float CAMERA_BACK_PER_EXTENT = 0.75f;
static const float CAMERA_FOV = 70.0f;
static const float CAMERA_FAR = 5000.0f;

static const int TERRAIN_TEXTURE_SIZE = 512; // height map pixels per side
static const int TERRAIN_LOCAL_SIZE = 16; // local_size_x and local_size_y in terrain.comp
static const int TERRAIN_GRID = 256; // grid vertices per side
static const float TERRAIN_SIZE = 400.0f; // world units per side. Same number in terrain.vert
static const GLuint HEIGHT_IMAGE_UNIT = 0; // "binding = 0" in terrain.comp
static const GLuint HEIGHT_TEXTURE_UNIT = 1; // "binding = 1" in terrain.vert


//Defines what the cameras frustum is so it can later be used to only render things within it 
Frustum createFrustumFromCamera(Camera& cam, float aspect, float fovY, float zNear, float zFar)
{
	Frustum frustum;
	const float halfVSide = zFar * tanf(fovY * .5f);
	const float halfHSide = halfVSide * aspect;
	const glm::vec3 frontMultFar = zFar * cam.getForward();

	frustum.nearFace = { cam.getPos() + zNear * cam.getForward(), cam.getForward() };
	frustum.farFace = { cam.getPos() + frontMultFar, -cam.getForward() };
	frustum.rightFace = { cam.getPos(), glm::normalize(glm::cross(frontMultFar - cam.getRight() * halfHSide, cam.getUp())) };
	frustum.leftFace = { cam.getPos(), glm::normalize(glm::cross(cam.getUp(),frontMultFar + cam.getRight() * halfHSide)) };
	frustum.topFace = { cam.getPos(), glm::normalize(glm::cross(cam.getRight(), frontMultFar - cam.getUp() * halfVSide)) };
	frustum.bottomFace = { cam.getPos(), glm::normalize(glm::cross(frontMultFar + cam.getUp() * halfVSide, cam.getRight())) };

	return frustum;
}


MainGame::MainGame()
{
	_gameState = GameState::PLAY;
	objectCount = START_OBJECT_COUNT;
	moveTimeLoc = moveDtLoc = moveCountLoc = moveHalfSideLoc = moveBoxHeightLoc = -1;
	cameraUBO = 0;
	modelSSBO = 0;
	positionSSBO = 0;
	velocitySSBO = 0;
	frameIndex = 0;
	computeTimer[0] = computeTimer[1] = 0;
	drawTimer[0] = drawTimer[1] = 0;
	frameStart = 0;
	updateMsTotal = submitMsTotal = computeMsTotal = drawMsTotal = frameMsTotal = 0.0;
	framesTimed = 0;
	counter = 0.0f;
	deltaSeconds = 0.0f;
	heightTexture = 0;
	terrainTimeLoc = -1;
}

MainGame::~MainGame()
{
	glDeleteQueries(2, computeTimer);
	glDeleteQueries(2, drawTimer);
	glDeleteBuffers(1, &velocitySSBO);
	glDeleteBuffers(1, &positionSSBO);
	glDeleteBuffers(1, &modelSSBO);
	glDeleteBuffers(1, &cameraUBO);
	glDeleteTextures(1, &heightTexture);
}

void MainGame::run()
{
	initSystems();
	gameLoop();
}

void MainGame::initSystems()
{
	_gameDisplay.initDisplay();

	//Loads the same model but in different poly counts
	ball1.loadModel("..\\res\\sphere.obj");
	ball2.loadModel("..\\res\\sphereloweres.obj");
	ball3.loadModel("..\\res\\spherelowestres.obj");

	//Loads the same model but in different poly counts
	waterBomb.loadModel("..\\res\\mine.obj");
	waterBomb2.loadModel("..\\res\\mine2.obj");
	waterBomb3.loadModel("..\\res\\mine3.obj");

	//Loads every texture and shader used
	explodingTexture.load("..\\res\\Paper.jpg");
	waterTexture.load("..\\res\\water2.jpg");
	waterFoamTexture.load("..\\res\\waterFoamTexture.png");
	eMappingTexture.load("..\\res\\Paper.jpg");
	terrainDrawShader.init("..\\res\\terrain.vert", "..\\res\\object.frag");
	eMapping.init("..\\Lab2\\eMapping.vert", "..\\Lab2\\eMapping.frag");
	geoShader.initGeo("..\\res\\shaderGeoText.vert", "..\\res\\shaderGeoText.geom", "..\\res\\shaderGeoText.frag");

	waterFoamTexture.Bind(3);
	waterTexture.Bind(4);
	terrainCompShader.initCompute("..\\res\\terrain.comp");
	terrainTimeLoc = glGetUniformLocation(terrainCompShader.getID(), "time");

	std::vector<std::string> faces
	{
		"..\\res\\skybox\\right.jpg",
		"..\\res\\skybox\\left.jpg",
		"..\\res\\skybox\\top.jpg",
		"..\\res\\skybox\\bottom2.jpg",
		"..\\res\\skybox\\front.jpg",
		"..\\res\\skybox\\back.jpg"
	};
	skybox.init(faces);

	waterTransform.SetPos(glm::vec3(0.0f));

	initGpuBuffers();   // before layoutGrid, which uploads into them
	layoutGrid();
	placeCamera();

	//Defines each LOD layer for the ball model
	ballLodModel.addLODLevel(ball1, 50.0f);
	ballLodModel.addLODLevel(ball2, 100.0f);
	ballLodModel.addLODLevel(ball3, 1000.0f);

	//Defines each LOD layer for the mine model
	mineLodModel.addLODLevel(waterBomb, 50.0f);
	mineLodModel.addLODLevel(waterBomb2, 100.0f);
	mineLodModel.addLODLevel(waterBomb3, 1000.0f);
}

void MainGame::initTerrain()
{
	glCreateTextures(GL_TEXTURE_2D, 1, &heightTexture);
	glTextureStorage2D(heightTexture, 1, GL_R32F, TERRAIN_TEXTURE_SIZE,TERRAIN_TEXTURE_SIZE);
	glTextureParameteri(heightTexture, GL_TEXTURE_MIN_FILTER, GL_NEAREST); // the vertex shader uses texelFetch
	glTextureParameteri(heightTexture, GL_TEXTURE_MAG_FILTER, GL_NEAREST);

	std::vector<Vertex> vertices(TERRAIN_GRID * TERRAIN_GRID);

	for (int j = 0; j < TERRAIN_GRID; j++)
	{
		for (int i = 0; i < TERRAIN_GRID; i++)
		{
			const float u = (float)i / (TERRAIN_GRID - 1);
			const float v = (float)j / (TERRAIN_GRID - 1);
			Vertex& vertex = vertices[j * TERRAIN_GRID + i];
			vertex.position = glm::vec3((u - 0.5f) * TERRAIN_SIZE, 0.0f, (v - 0.5f) *
				TERRAIN_SIZE);
			vertex.texCoord = glm::vec2(u, v);
			vertex.normal = glm::vec3(0.0f, 1.0f, 0.0f); // terrain.vert works the real one out
		}
	}

	std::vector<unsigned int> indices;

	for (int j = 0; j < TERRAIN_GRID - 1; j++)
	{
		for (int i = 0; i < TERRAIN_GRID - 1; i++)
		{
			const unsigned int a = j * TERRAIN_GRID + i;
			const unsigned int b = a + TERRAIN_GRID; // one row on
			indices.push_back(a);
			indices.push_back(b);
			indices.push_back(a + 1);
			indices.push_back(a + 1);
			indices.push_back(b);
			indices.push_back(b + 1);
		}
	}

	//Defines a collider for the terrain so it can then be culled
	terrainCollider = AABB(glm::vec3(0.0f, -10.0f, 0.0f), TERRAIN_SIZE * 0.5f, 15.0f, TERRAIN_SIZE * 0.5f);

	terrainMesh.init(vertices.data(), (unsigned int)vertices.size(), indices.data(), (unsigned int)indices.size());
}

// the grid's width in world units, never less than MIN_CAMERA_EXTENT
float MainGame::gridExtent()
{
	float extent = gridSide() * GRID_SPACING;
	if (extent < MIN_CAMERA_EXTENT)
		extent = MIN_CAMERA_EXTENT;
	return extent;
}

void MainGame::layoutGrid()
{
	objTransforms.resize(objectCount);
	aabbColliders.resize(objectCount); 

	int side = gridSide(); 

	int index = 0; 

	//Loops through the x and z coordinates inside the grid and sets the objects positions and scales within them
	for (int z = 0; z < side && index < objectCount; z++)
	{
		for (int x = 0; x < side && index < objectCount; x++)
		{
			if (objectCount >= 2)
			{
				objTransforms[0].SetPos(glm::vec3(10.0, 0.0, 0.0));
				objTransforms[0].SetScale(glm::vec3(2.0f));

				objTransforms[1].SetPos(glm::vec3(-10.0, 0.0, 0.0));
				objTransforms[1].SetScale(glm::vec3(2.0f));
			}

			//Gives objects a collider for the camera to know whether or not to cull the object 
			aabbColliders[index] = AABB(glm::vec3(0.0f), 5.0f, 5.0f, 5.0f);

			++index;
		}
	}
}

void MainGame::placeCamera()
{
	float extent = gridExtent();
	myCamera.initCamera(glm::vec3(0.0f, extent * CAMERA_HEIGHT_PER_EXTENT, -extent * CAMERA_BACK_PER_EXTENT), CAMERA_FOV, (float)_gameDisplay.getWidth() / _gameDisplay.getHeight(), 0.1f, CAMERA_FAR);
	myCamera.setLook(glm::vec3(0.0f, 0.0f, 0.0f));
}

int MainGame::gridSide()
{
	return (int)ceilf(sqrtf((float)objectCount));
}

void MainGame::initGpuBuffers()
{
	// Week 7: camera UBO, SubData every frame
	glCreateBuffers(1, &cameraUBO);
	glNamedBufferStorage(cameraUBO, sizeof(CameraData), nullptr, GL_DYNAMIC_STORAGE_BIT);
	glBindBufferBase(GL_UNIFORM_BUFFER, CAMERA_BINDING, cameraUBO);

	// two timer pairs, compute then draw, each read a frame late
	glCreateQueries(GL_TIME_ELAPSED, 2, computeTimer);
	glCreateQueries(GL_TIME_ELAPSED, 2, drawTimer);

	initTerrain();
}

void MainGame::updateCameraBuffer()
{
	CameraData cd;
	cd.view = myCamera.getView();
	cd.projection = myCamera.getProjection();
	cd.position = myCamera.getPos();
	cd.pad = 0.0f;
	glNamedBufferSubData(cameraUBO, 0, sizeof(cd), &cd);
}


void MainGame::dispatchTerrain()
{
	glBindImageTexture(HEIGHT_IMAGE_UNIT, heightTexture, 0, GL_FALSE, 0,GL_WRITE_ONLY, GL_R32F);
	terrainCompShader.Bind();

	glUniform1f(terrainTimeLoc, counter);

	float camPosZ = myCamera.getPos().z;

	//Lowers the terrains octaves when the camera is really far back in order to boost performance and use a makeshift LOD system
	if (camPosZ < -600.0f)
	{
		std::cout << "2 octaves" << std::endl;
		terrainCompShader.setInt("OCTAVES", 2);
	}

	else if (camPosZ < -50.0f)
	{
		terrainCompShader.setInt("OCTAVES", 8);
	}

	// Round up in x and y. 512 / 16 is exactly 32 here, but another size may not divide.
	const GLuint groups = (GLuint)((TERRAIN_TEXTURE_SIZE + TERRAIN_LOCAL_SIZE - 1) / TERRAIN_LOCAL_SIZE);
	glDispatchCompute(groups, groups, 1);

	// The vertex shader samples what the dispatch wrote. The bit names the reader: a texture fetch.
    glMemoryBarrier(GL_TEXTURE_FETCH_BARRIER_BIT);
}

void MainGame::drawBall(Transform& objTransform)
{
	eMapping.Bind();
	eMappingTexture.Bind(0);
	eMapping.setMat4("model", objTransform.GetModel());
	eMapping.setMat4("view", myCamera.getView());
	eMapping.setMat4("projection", myCamera.getProjection());
	eMapping.setVec3("cameraPos", myCamera.getPos());
	eMapping.setInt("sampleTexture", 0);
	eMapping.setInt("skybox", 2);

	//Ensures the correct version of the ball is drawn based on distance
	ballLodModel.render(myCamera.getPos(), objTransform.GetPos());
}

void MainGame::drawExplosion(Transform& objTransform)
{
	geoShader.Bind(); 
	explodingTexture.Bind(0);
	geoShader.setMat4("transform", myCamera.getViewProjection());
	geoShader.setFloat("time", counter);
	geoShader.setInt("sampleTexture", 0);

	//Ensures the correct version of the mine is drawn based on distance
	mineLodModel.render(myCamera.getPos(), objTransform.GetPos());
}

void MainGame::drawTerrain()
{
	glBindTextureUnit(HEIGHT_TEXTURE_UNIT, heightTexture);
	terrainDrawShader.Bind();
	terrainDrawShader.setInt("waterTexture", 4); 
	terrainDrawShader.setInt("waterFoamTexture", 3);
	terrainDrawShader.setInt("skybox", 2);
	terrainDrawShader.setVec3("viewPos", myCamera.getPos());

	terrainMesh.draw();
}

void MainGame::beginTimer(GLuint* queries)
{
	glBeginQuery(GL_TIME_ELAPSED, queries[frameIndex & 1]);
}

void MainGame::endTimer()
{
	glEndQuery(GL_TIME_ELAPSED);
}

// last frame's query. This frame's has not run yet and asking for it would stall.
double MainGame::readTimer(GLuint* queries)
{
	if (frameIndex == 0)
		return 0.0;
	GLuint64 ns = 0;
	glGetQueryObjectui64v(queries[(frameIndex + 1) & 1], GL_QUERY_RESULT, &ns);
	return ns / 1.0e6;
}

static double msSince(Uint64 then)
{
	return (SDL_GetPerformanceCounter() - then) * 1000.0 / SDL_GetPerformanceFrequency();
}

void MainGame::recordFrameTime()
{
	Uint64 now = SDL_GetPerformanceCounter();
	if (frameStart != 0)
	{
		double frameMs = (now - frameStart) * 1000.0 / SDL_GetPerformanceFrequency();
		deltaSeconds = (float)(frameMs / 1000.0);   // dt for move.comp next frame
		counter += deltaSeconds;
		frameMsTotal += frameMs;
	}
	frameStart = now;

	framesTimed++;

	//A debug message to check if there are any performance bottlenecks
	if (framesTimed == FRAMES_PER_TIMING_PRINT)
	{
		static const char* names[] = { "", "cpu update", "compute move" };
		std::cout << "  " << objectCount << " objects"
			<< "  update " << updateMsTotal / framesTimed << " ms"
			<< "  submit " << submitMsTotal / framesTimed << " ms"
			<< "  compute " << computeMsTotal / framesTimed << " ms"
			<< "  draw " << drawMsTotal / framesTimed << " ms"
			<< "  frame " << frameMsTotal / framesTimed << " ms" << std::endl;
		updateMsTotal = submitMsTotal = computeMsTotal = drawMsTotal = frameMsTotal = 0.0;
		framesTimed = 0;
	}
}

void MainGame::gameLoop()
{
	while (_gameState != GameState::EXIT)
	{
		processInput();
		drawGame();
	}
}

void MainGame::processInput()
{
	SDL_Event evnt;
	while (SDL_PollEvent(&evnt))
	{
		switch (evnt.type)
		{
		case SDL_QUIT:
			_gameState = GameState::EXIT;
			break;
		case SDL_KEYDOWN:
			if (evnt.key.repeat)   // a held key must not fire again
				break;

			//Allows camera movement with wasd 
			if (evnt.key.keysym.sym == SDLK_UP)
			{
				myCamera.MoveForward(5.0f);
			}

			if (evnt.key.keysym.sym == SDLK_DOWN)
			{
				myCamera.MoveBack(5.0f);
			}

			if (evnt.key.keysym.sym == SDLK_RIGHT)
			{
				myCamera.MoveRight(5.0f);
			}

			if (evnt.key.keysym.sym == SDLK_LEFT)
			{
				myCamera.MoveLeft(5.0f);
			}

			break;
		}
	}
}

void MainGame::drawGame()
{
	_gameDisplay.clearDisplay(0.8f, 0.8f, 0.8f, 1.0f);

	float aspect = (float)_gameDisplay.getWidth() / _gameDisplay.getHeight();

	//Creates a new cameraFrustum and ensures that it's pos and rot are always tracked
	Frustum camFrustum = createFrustumFromCamera(myCamera, aspect, glm::radians(CAMERA_FOV), 0.1f, CAMERA_FAR);


	Uint64 t0 = SDL_GetPerformanceCounter();
	updateCameraBuffer();
	beginTimer(computeTimer);

	//Reduces unneccesary compute usage by only dispatching terrain every 4 frames. 
	//Makes no visible difference and is much better for performance
	if (frameIndex % 4 == 0)
	{
		dispatchTerrain();
	}

	endTimer();
	updateMsTotal += msSince(t0);

	beginTimer(drawTimer);
	glActiveTexture(GL_TEXTURE2);
	glBindTexture(GL_TEXTURE_CUBE_MAP, skybox.textureID);
	skybox.draw(&myCamera);

	if(terrainCollider.isOnFrustum(camFrustum, waterTransform))
	{
		drawTerrain();
	}

	else
	{
		std::cout << "Terrain is culled" << std::endl;
	}

	// submit: CPU time to issue the draw, not to run it. Mode 1 also issues its upload here.
	Uint64 t1 = SDL_GetPerformanceCounter();

	for (int i = 0; i < objectCount; i++)
	{
		//Checks if the current object in the loop is within the bounds of the camera frustum
		if (aabbColliders[i].isOnFrustum(camFrustum, objTransforms[i]))
		{
			if (i == 0)
			{
				drawBall(objTransforms[i]);
			}

			else if (i == 1)
			{
				drawExplosion(objTransforms[i]);
			}
		}

		//Culls any object that isn't terrain that is outside the frustum
		else
		{
			std::cout << "These objs are culled" << std::endl;
		}
	}

	submitMsTotal += msSince(t1);
	endTimer();

	computeMsTotal += readTimer(computeTimer);   // outside the CPU regions: a read can wait
	drawMsTotal += readTimer(drawTimer);

	_gameDisplay.swapBuffer();
	frameIndex++;
	recordFrameTime();
}
