using System;
namespace QuackQuack.Core.Run
{
    public static class SnapshotValue
    {
        public static void Require(bool valid,string message)
        {if(!valid)throw new ArgumentException(message);}
        public static float Single(double value)
        {Require(!double.IsNaN(value)&&!double.IsInfinity(value)&&value>=-float.MaxValue&&value<=float.MaxValue,"Invalid saved float.");return (float)value;}
        public static int Int(long value)
        {Require(value>=0&&value<=int.MaxValue,"Invalid saved integer.");return (int)value;}
    }
}
