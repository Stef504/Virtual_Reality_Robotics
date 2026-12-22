```
This is an installation guide for Unity and ROS integration. The other steps also include the necessary packages for the Assignment of Virtual Reality for Robotics. 
```

## ROS Integration:
The steps up to `Install Unity Robotics Demo` (excluding) are used to just setup the connecting bridge between Unity and the ROS2 Docker container. 

The steps included in the `Install Unity Robotics Demo` are used when following the tutorials offered to familiarize yourself with ROS and Unity integration. 

Following the tutorial on: https://github.com/Unity-Technologies/Unity-Robotics-Hub/blob/main/tutorials/ros_unity_integration/setup.md#ros2-environment 

You don't have to have your projects in the same folder as their, as its just a setup for the ROS Docker. Create the new Unity Project (3D)

## For the Assignment: 
Follow `Getting Started` section on https://github.com/subhransu10/Autonomous_Driving_in_an_Urban_Environment/tree/main 

### Personal Usage
I followed a tutorial and am using the docker. Everything was done on Windows. 

The Docker environment includes the demo packages. The `colcon build` command must run inside the terminal where the Docker container is running.

To Run Docker Container:
Go to the folder where you cloned the git, and type the following commands:

```bash
 docker run -it --rm -p 10000:10000 foxy /bin/bash

```
The --rm removes the build/ install/ and log/ files. 
The 
```bash
/home/dev_ws# 
```
Is the correct root folder to run this command. 

### Attempting the Publisher Tutorial
https://github.com/Unity-Technologies/Unity-Robotics-Hub/blob/main/tutorials/ros_unity_integration/publisher.md

Changing from Microsft Visual Studio to Visual Studio Code:

- Window -> Porject manager
- Project Manager -> in the Unity Registry -> search Visual Studio editor (unblock it)
- Edit -> Preferences 
- Preferences -> External Tools
- External Tools -> External Script editor -> Visual Studio Code

In Visual Studio Code download the `Unity` extention from Microsoft

# Ros Commands

If you want to use the `ros2 topic list` command you have to first connect to Docker, in your VS Code or Windows terminal. Using the following command:

```bash
docker ps
```

```bash
docker exec -it <name of conatiner> /bin/bash
```
<name of conatiner> is the name of the Docker container. Found using:

Don't forget to:

```bash
source install/setup.bash
```

Then ensure to start the *TCP Server Endpoint*. In the docker terminal run the following command: 

```bash
ros2 run ros_tcp_endpoint default_server_endpoint --ros-args -p ROS_IP:=0.0.0.0 
```
Ensure you have entered `Play Mode` in Unity.

In the VS Code or Terminal type the following: 

```bash
ros2 topic list
```
and whatever ros commands you need. 

Always use `Ctrl + C` to exit, so it brings you back to Docker root.

# Installing Nav2 for Windows:

```Bash
# 1. Update package index
sudo apt update

# 2. Install Nav2 and bringup packages using the container's $ROS_DISTRO variable
sudo apt install -y ros-$ROS_DISTRO-navigation2 ros-$ROS_DISTRO-nav2-bringup
```

# Changed to Lyrical for the project

**Folder Location:**

Docker File:
*Unity-Robotics-Hub\tutorials\ros_unity_integration\ros2_docker\Dockerfile*
This DockerFile has been altered to Lyrical and can be located within another repository. 

Package Folders:
Where we need to add the *city_nav2* package
*Unity-Robotics-Hub\tutorials\ros_unity_integration\ros2_packages*
```
city_nav2 is given in the folder attached to this branch
```

**Execution:**
Open Powershell inside *Unity-Robotics-Hub\tutorials\ros_unity_integration*, and run the following command:

```bash
docker build -t lyrical -f ros2_docker/Dockerfile .

```
This is run once as it builds a permenant jazzy image on hard drive. Only re-run the command if you ever change the *Dockerfile*

Starting the container:
This is specified with the Docker given by Unity Robotics Hub.
```bash
docker run -it -p 10000:10000 --name ros2_nav ` -v "path\to\Unity-Robotics-Hub\tutorials\ros_unity_integration\ros2_packages\city_nav2:/home/dev_ws/src/city_nav2" `
  lyrical /bin/bash

```
This ensures that the added packages gets mounted on the docker and updates with any changes to the package. For furture addition of packages you can group a package folder and just remount according to that folder. 

```bash
docker run -it -p 10000:10000 --name ros2_nav `
  -v "C:\...\ros2_packages\my_packages:/home/dev_ws/src/my_packages" `
  lyrical /bin/bash
```

Afterwards you can start the docker with this command:
```bash
docker start -ai ros2_nav
```

And to connect to the docker:
```bash
docker exec -it ros2_nav bash
```

Then ensure to start the *TCP Server Endpoint*. In the docker terminal run the following command: 

```bash
ros2 run ros_tcp_endpoint default_server_endpoint --ros-args -p ROS_IP:=0.0.0.0 
```