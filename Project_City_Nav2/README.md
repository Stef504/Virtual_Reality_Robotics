## COMMANDS

All commands are assumed to be applied within an established ROS2 connection. 

# First setup
1) Open the Project_City_Nav2 folder both in VSCode and in Unity
2) In Unity, while in scene mode, press the following buttons:
    - Tools -> Student1 -> Setup Nav2 planner on car (connect the nav2 planner to the pilot car)
    - Tools -> Student3 -> Connect Pedestrian Safety to Car (after the previous step; pedestrians in the driving corridor slow down or stop the pilot car through `IVehicleSpeedLimiter`)
    - Tools -> Student1 -> Export Nav2 map, then, in the new _Nav2 map export_ window: 
    - Detect ground height and fit area to the city -> Export map 
    This provides Nav2 the environment in which it is allowed to move (NOT COUNTING CARS AND PEDESTRIANS, ONLY ROADS)
3) In VSCode, with the project folder open: 
```
source /opt/ros/[ROS version]/setup.bash
cd <folder path>/Planner_ws
colcon build
```  
It is only necessary to build the entire folder the first time you run the project because of the _ROS TCP Endpoint_ folder, which allows the project to connect with ROS. Stderr output is not harmful.

3b) Lane costs: after exporting a new map, copy it into `Planner_ws/src/city_nav2/maps` and regenerate the lane cost map (the cost function is the `lane_costmap_generator` section of `config/nav2_params.yaml`):
```
cd Planner_ws/src/city_nav2
python3 tools/make_lane_costmap.py
```

4) After the commands above, it is only necessary to build city_nav2 if there are modifications on either the map or any folder files, such as the launch file. Use the following commands:
```
colcon build --symlink-install --packages-select city_nav2
source install/setup.bash
ros2 launch city_nav2 city_nav2.launch.py
``` 
After running these commands, wait for the terminal to repeatedly display the following output:
```
[planner_server-4] [INFO] [1797264488.712619224] [global_costmap.global_costmap]: Timed out waiting for transform from base_link to map to become available, tf error: Invalid frame ID "base_link" passed to canTransform argument source_frame - frame does not exist
```
This means that the planner is ready to be connected with our project.

5) After step 4, in Unity, click Play in the game view. A window should appear with the nav2 status and the possible routes to follow. If you see nav2: ready, you're set. You can also double check the planner connection by looking the arrows on the top right: if they're not red, the connection is stable.   