using RosMessageTypes.Geometry;
using RosMessageTypes.Nav;
using RosMessageTypes.Tf2;
using Unity.Robotics.ROSTCPConnector;
using Unity.Robotics.ROSTCPConnector.ROSGeometry;
using UnityEngine;

namespace CityNavigation.Ros
{
    // Publishes /odom and the odom -> base_link transform with the actual car pose (perfect localization).
    // The map and odom frames coincide; the plane is flattened to z = 0 because Nav2 works in 2D.
    public class RosOdomTfPublisher : MonoBehaviour
    {
        public string odomTopic = "/odom";
        public string tfTopic = "/tf";
        public string odomFrame = "odom";
        public string baseFrame = "base_link";
        public float rate = 30f;

        private ROSConnection ros;
        private Rigidbody body;
        private float nextPublish;
        private float prevTime;
        private float prevYawDeg;

        private void Start()
        {
            ros = ROSConnection.GetOrCreateInstance();
            ros.RegisterPublisher<OdometryMsg>(odomTopic);
            ros.RegisterPublisher<TFMessageMsg>(tfTopic);
            body = GetComponent<Rigidbody>();
            prevTime = Time.time;
            prevYawDeg = transform.eulerAngles.y;
        }

        private void Update()
        {
            if (Time.time < nextPublish) return;
            nextPublish = Time.time + 1f / rate;

            float dt = Time.time - prevTime;
            float yawDeg = transform.eulerAngles.y;
            float yawRate = dt > 1e-4f ? -Mathf.DeltaAngle(prevYawDeg, yawDeg) * Mathf.Deg2Rad / dt : 0f;
            prevTime = Time.time;
            prevYawDeg = yawDeg;

            Vector3 flat = transform.position;
            flat.y = 0f;
            var p = flat.To<FLU>();
            var q = Quaternion.Euler(0f, yawDeg, 0f).To<FLU>();
            var position = new PointMsg(p.x, p.y, p.z);
            var orientation = new QuaternionMsg(q.x, q.y, q.z, q.w);

            Vector3 planarForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
            float forwardSpeed = body ? Vector3.Dot(body.velocity, planarForward) : 0f;

            var odom = new OdometryMsg
            {
                header = RosTime.Header(odomFrame),
                child_frame_id = baseFrame,
                pose = new PoseWithCovarianceMsg(new PoseMsg(position, orientation), new double[36]),
                twist = new TwistWithCovarianceMsg(
                    new TwistMsg(new Vector3Msg(forwardSpeed, 0, 0), new Vector3Msg(0, 0, yawRate)),
                    new double[36])
            };
            ros.Publish(odomTopic, odom);

            var tf = new TransformStampedMsg(
                RosTime.Header(odomFrame), baseFrame,
                new TransformMsg(new Vector3Msg(p.x, p.y, p.z), orientation));
            ros.Publish(tfTopic, new TFMessageMsg(new[] { tf }));
        }
    }
}
