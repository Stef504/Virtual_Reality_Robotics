import math

import rclpy
from nav2_msgs.action import ComputePathToPose
from nav_msgs.msg import Path
from geometry_msgs.msg import PoseStamped
from rclpy.action import ActionClient
from rclpy.node import Node
from std_msgs.msg import String


# The end of a leg is the start of the next one, but a pose accepted as a goal can be refused as a start
# ("Start occupied"): the heading it ends with is not always one the planner accepts at that point (this
# happens near walls, and with the lane footprint of nav2_params.yaml). In that case the next leg is tried
# again with the start heading turned by these angles (degrees).
START_HEADING_RETRIES = [0.0, -10.0, 10.0, -20.0, 20.0, -30.0, 30.0, -45.0, 45.0]


def turned(pose, degrees):
    """Copy of a PoseStamped with its heading turned by the given angle."""
    out = PoseStamped()
    out.header = pose.header
    out.pose.position = pose.pose.position
    q = pose.pose.orientation
    yaw = 2.0 * math.atan2(q.z, q.w) + math.radians(degrees)
    out.pose.orientation.z = math.sin(yaw / 2.0)
    out.pose.orientation.w = math.cos(yaw / 2.0)
    return out


class RoutePlanner(Node):
    """Turns sparse waypoints from Unity into a dense path using the Nav2 planner_server.

    /unity/route         nav_msgs/Path    waypoints in the map frame (first = start; only its orientation is used)
    /unity/planned_path  nav_msgs/Path    dense path through all the waypoints
    /unity/plan_status   std_msgs/String  PLANNING | OK | FAILED: <reason>

    The route is planned one leg at a time. The planner picks the arrival heading of each leg
    (goal_heading_mode: ALL_DIRECTION) and the next leg starts with that heading, so the path is
    continuous. Imposing a heading on the waypoints (e.g. the direction of the straight line to the
    next one) makes legs fail whenever it is not drivable, e.g. across a block or near a dead end.
    """

    def __init__(self):
        super().__init__('route_planner')
        self.client = ActionClient(self, ComputePathToPose, 'compute_path_to_pose')
        self.path_pub = self.create_publisher(Path, '/unity/planned_path', 10)
        self.status_pub = self.create_publisher(String, '/unity/plan_status', 10)
        self.create_subscription(Path, '/unity/route', self.on_route, 10)
        self.generation = 0

    def publish_status(self, text):
        self.get_logger().info('status: ' + text)
        self.status_pub.publish(String(data=text))

    def on_route(self, msg):
        if len(msg.poses) < 2:
            self.publish_status('FAILED: at least 2 waypoints are required')
            return
        if not self.client.wait_for_server(timeout_sec=2.0):
            self.publish_status('FAILED: Nav2 planner not ready')
            return

        frame = msg.header.frame_id or 'map'
        waypoints = []
        for p in msg.poses:
            pose = PoseStamped()
            pose.header.frame_id = frame
            pose.pose.position.x = p.pose.position.x
            pose.pose.position.y = p.pose.position.y
            # replaced for the actual Unity heading, which is used for the first waypoint only. 
            # The planner chooses the heading for the rest of the waypoints.
            pose.pose.orientation = p.pose.orientation
            #pose.pose.orientation.w = 1.0  # goal heading is chosen by the planner
            waypoints.append(pose)
        # The start keeps the actual car heading sent by Unity.
        waypoints[0].pose.orientation = msg.poses[0].pose.orientation

        self.generation += 1
        self.publish_status('PLANNING')
        self.plan_leg(waypoints, 1, waypoints[0], Path(), self.generation)

    def plan_leg(self, waypoints, index, start, plan, generation, attempt=0):
        goal = ComputePathToPose.Goal()
        goal.start = turned(start, START_HEADING_RETRIES[attempt])
        goal.goal = waypoints[index]
        goal.planner_id = 'GridBased'
        goal.use_start = True
        self.client.send_goal_async(goal).add_done_callback(
            lambda f: self.on_accepted(f, waypoints, index, start, plan, generation, attempt))

    def on_accepted(self, future, waypoints, index, start, plan, generation, attempt):
        if generation != self.generation:
            return
        handle = future.result()
        if not handle.accepted:
            self.publish_status('FAILED: goal rejected')
            return
        handle.get_result_async().add_done_callback(
            lambda f: self.on_result(f, waypoints, index, start, plan, generation, attempt))

    def on_result(self, future, waypoints, index, start, plan, generation, attempt):
        if generation != self.generation:
            return
        result = future.result().result
        # Only the chained starts are retried: the first one is the real car pose and must be respected.
        if (result.error_code == ComputePathToPose.Result.START_OCCUPIED and index > 1
                and attempt + 1 < len(START_HEADING_RETRIES)):
            self.plan_leg(waypoints, index, start, plan, generation, attempt + 1)
            return
        if result.error_code != 0 or not result.path.poses:
            reason = result.error_msg or 'code %d' % result.error_code
            self.publish_status('FAILED: waypoint %d: %s' % (index, reason))
            return

        leg = result.path
        if not plan.poses:
            plan.header = leg.header
            plan.poses = list(leg.poses)
        else:
            plan.poses.extend(leg.poses[1:])  # the first pose is the end of the previous leg

        if index + 1 < len(waypoints):
            end = PoseStamped()
            end.header = leg.header
            end.pose = leg.poses[-1].pose
            self.plan_leg(waypoints, index + 1, end, plan, generation)
        else:
            self.path_pub.publish(plan)
            self.publish_status('OK')


def main():
    rclpy.init()
    node = RoutePlanner()
    try:
        rclpy.spin(node)
    except KeyboardInterrupt:
        pass
    node.destroy_node()
    rclpy.try_shutdown()
