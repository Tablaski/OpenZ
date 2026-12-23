                                                                                                                                           
                                                                                                                                        
                                                                        
namespace OpenZ
{
    public partial class DayNight
    {
        void Awake() { OzLiveSet<DayNight>.Add(this); }
        void OnDestroy() { OzLiveSet<DayNight>.Remove(this); }
    }
}
