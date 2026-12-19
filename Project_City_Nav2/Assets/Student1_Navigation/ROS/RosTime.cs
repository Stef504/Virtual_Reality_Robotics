using RosMessageTypes.BuiltinInterfaces;
using RosMessageTypes.Std;
using UnityEngine;

namespace CityNavigation.Ros
{
    // All ROS messages use Unity's simulation time; Nav2 runs with use_sim_time:=true.
    public static class RosTime
    {
        public static TimeMsg Now()
        {
            double t = Time.timeAsDouble;
            int sec = (int)System.Math.Floor(t);
            return new TimeMsg(sec, (uint)((t - sec) * 1e9));
        }

        public static HeaderMsg Header(string frameId) => new HeaderMsg { stamp = Now(), frame_id = frameId };
    }
}
