import os

from ament_index_python.packages import get_package_share_directory
from launch import LaunchDescription
from launch.actions import DeclareLaunchArgument
from launch.conditions import IfCondition
from launch.substitutions import LaunchConfiguration
from launch_ros.actions import Node
from launch_ros.descriptions import ParameterFile


def generate_launch_description():
    share = get_package_share_directory('city_nav2')
    params_file = LaunchConfiguration('params_file')
    params = ParameterFile(params_file, allow_substs=True)
    sim_time = {'use_sim_time': True}

    return LaunchDescription([
        DeclareLaunchArgument(
            'map', default_value=os.path.join(share, 'maps', 'city_map.yaml'),
            description='Map exported from Unity (Tools > Student1 > Export Nav2 Map)'),
        DeclareLaunchArgument(
            'lane_map', default_value=os.path.join(share, 'maps', 'lane_cost.yaml'),
            description='Lane cost map (python3 tools/make_lane_costmap.py)'),
        DeclareLaunchArgument(
            'params_file', default_value=os.path.join(share, 'config', 'nav2_params.yaml')),
        DeclareLaunchArgument(
            'start_endpoint', default_value='true',
            description='Also start ROS-TCP-Endpoint (false if you launch it separately)'),

        Node(
            package='ros_tcp_endpoint',
            executable='default_server_endpoint',
            name='UnityEndpoint',
            output='screen',
            parameters=[{'ROS_IP': '0.0.0.0', 'ROS_TCP_PORT': 10000}],
            condition=IfCondition(LaunchConfiguration('start_endpoint')),
        ),
        # Perfect localization: Unity publishes odom -> base_link; map and odom coincide.
        Node(
            package='tf2_ros',
            executable='static_transform_publisher',
            name='map_to_odom',
            arguments=['--x', '0', '--y', '0', '--z', '0', '--yaw', '0', '--pitch', '0', '--roll', '0',
                       '--frame-id', 'map', '--child-frame-id', 'odom'],
        ),
        Node(
            package='nav2_map_server',
            executable='map_server',
            name='map_server',
            output='screen',
            parameters=[params, sim_time, {'yaml_filename': LaunchConfiguration('map')}],
        ),
        Node(
            package='nav2_map_server',
            executable='map_server',
            name='lane_map_server',
            output='screen',
            parameters=[params, sim_time, {'yaml_filename': LaunchConfiguration('lane_map')}],
        ),
        Node(
            package='nav2_planner',
            executable='planner_server',
            name='planner_server',
            output='screen',
            parameters=[params, sim_time],
        ),
        Node(
            package='nav2_lifecycle_manager',
            executable='lifecycle_manager',
            name='lifecycle_manager_planning',
            output='screen',
            parameters=[sim_time, {'autostart': True, 'node_names': ['map_server', 'lane_map_server', 'planner_server']}],
        ),
        Node(
            package='city_nav2',
            executable='route_planner',
            name='route_planner',
            output='screen',
            parameters=[sim_time],
        ),
    ])
