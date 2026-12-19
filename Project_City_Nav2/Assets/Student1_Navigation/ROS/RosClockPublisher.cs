using RosMessageTypes.Rosgraph;
using Unity.Robotics.ROSTCPConnector;
using UnityEngine;

namespace CityNavigation.Ros
{
    [DefaultExecutionOrder(-100)]
    public class RosClockPublisher : MonoBehaviour
    {
        public string topic = "/clock";
        private ROSConnection ros;

        private void Start()
        {
            ros = ROSConnection.GetOrCreateInstance();
            ros.RegisterPublisher<ClockMsg>(topic);
        }

        private void Update() => ros.Publish(topic, new ClockMsg(RosTime.Now()));
    }
}
