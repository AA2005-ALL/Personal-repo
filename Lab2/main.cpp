#include <iostream>
#include <string>
#include <cstdlib>
#include "MainGame.h"

int main(int argc, char** argv) //argument used to call SDL main
{
	MainGame mainGame;
	mainGame.run();

	return 0;
}