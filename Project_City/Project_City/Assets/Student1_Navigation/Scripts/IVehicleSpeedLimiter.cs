namespace CityNavigation
{
    // Interface shared with Student 3 (pedestrian safety): whoever uses it can slow down
    // or stop the car without touching the navigation logic.
    public interface IVehicleSpeedLimiter
    {
        // factor: 1 = normal speed, 0.5 = half speed, 0 = stop. The most restrictive limit among all sources applies.
        void SetSpeedLimit(object source, float factor);
        void ClearSpeedLimit(object source);
        float CurrentSpeed { get; }
    }
}
