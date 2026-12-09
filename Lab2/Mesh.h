#pragma once

#include "Texture.h"
#include <vector>
#include <iostream>
#include <glm\glm.hpp>
#include <GL\glew.h>
#include <string>
#include "obj_loader.h"

using namespace std;

struct Vertex
{
	glm::vec3 position;   // offset 0
	glm::vec2 texCoord;   // offset 12
	glm::vec3 normal;     // offset 20
};                        // 32 bytes per vertex
static_assert(sizeof(Vertex) == 32, "Vertex layout changed");


struct Sphere
{
public:

	Sphere() {}

	Sphere(glm::vec3& pos, float radius)
	{
		this->pos = pos;
	}

	glm::vec3 GetPos() { return pos; }
	float GetRadius() { return radius; }

	void SetPos(glm::vec3 pos)
	{
		this->pos = pos;
	}

	void SetRadius(float radius)
	{
		this->radius = radius;
	}

private:
	glm::vec3 pos;
	float radius;
};

class Mesh
{
public:
	Mesh();
	~Mesh();


	void draw();
	void drawInstanced(unsigned int instanceCount);
	void init(Vertex* vertices, unsigned int numVertices, unsigned int* indices, unsigned int numIndices);
	void loadModel(const std::string& filename);
	void initModel(const IndexedModel& model);

	void updateSphereData(glm::vec3 pos, float radius);
	glm::vec3 getSpherePos() { return meshSphere.GetPos(); }
	float getSphereRadius() { return meshSphere.GetRadius(); }

	GLuint vao;
	unsigned int drawCount; //how much of the vertexArrayObject do we want to draw

private:

	enum
	{
		POSITION_VERTEXBUFFER,
		TEXCOORD_VB,
		NORMAL_VB,
		NUM_BUFFERS
	};

	Sphere meshSphere;
	GLuint vertexArrayObject;
	GLuint vbo;
	GLuint ebo;
};

struct LODLevel {
	const Mesh* geometry;
	float maxDistanceSquared;
};

class DiscreteLODModel 
{

private:
	std::vector<LODLevel> lodLevels;

public:
	// Insert levels in order from most detailed (closest) to least detailed (furthest)
	void addLODLevel(const Mesh& mesh, float maxDistance) 
	{
		LODLevel level;
		level.geometry = &mesh;

		// Pre-calculate squared distance
		level.maxDistanceSquared = maxDistance * maxDistance;
		lodLevels.push_back(level);
	}

	void render(const glm::vec3& cameraPos, const glm::vec3& modelPos) 
	{
		if (lodLevels.empty())
		{
			return;
		}

		// Calculate squared distance from camera to model
		glm::vec3 distanceVector = cameraPos - modelPos;
		float distSquared = glm::dot(distanceVector, distanceVector);

		// Iterate through levels and find the first one that fits the distance
		int selectedLOD = 0;
		for (size_t i = 0; i < lodLevels.size(); ++i) 
		{
			selectedLOD = i;

			if (distSquared < lodLevels[i].maxDistanceSquared) 
			{
				break; // We found the correct LOD level
			}
		}

		// Bind and draw the selected mesh
		glBindVertexArray(lodLevels[selectedLOD].geometry->vao);
		glDrawElements(GL_TRIANGLES, lodLevels[selectedLOD].geometry->drawCount, GL_UNSIGNED_INT, 0);
		glBindVertexArray(0);
	}
};