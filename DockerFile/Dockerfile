FROM ros:lyrical-ros-base

ENV DEBIAN_FRONTEND=noninteractive

# Install git, colcon, and Nav2 packages
RUN apt-get update && apt-get install -y \
    git \
    python3-colcon-common-extensions \
    ros-lyrical-navigation2 \
    ros-lyrical-nav2-bringup \
    && rm -rf /var/lib/apt/lists/*

# Make ROS2 Workspace Dirs
RUN mkdir -p /home/dev_ws/src

# Copy ROS2 packages (including city_nav2) into workspace
COPY ./ros2_packages/ /home/dev_ws/src

# Check out ROS-TCP-Endpoint, ROS2 branch
RUN git clone https://github.com/Unity-Technologies/ROS-TCP-Endpoint /home/dev_ws/src/ros_tcp_endpoint -b main-ros2

# Reference script with commands to source workspace
COPY ./ros2_docker/source_ros.sh /home/dev_ws/source_ros.sh

# Build the workspace
WORKDIR /home/dev_ws
RUN . /opt/ros/lyrical/setup.sh && colcon build

# Auto-source ROS 2 lyrical and workspace, and cd into workspace on sign in
RUN echo "source /opt/ros/lyrical/setup.bash" >> ~/.bashrc && \
    echo "cd /home/dev_ws" >> ~/.bashrc && \
    echo "source /home/dev_ws/install/local_setup.bash" >> ~/.bashrc