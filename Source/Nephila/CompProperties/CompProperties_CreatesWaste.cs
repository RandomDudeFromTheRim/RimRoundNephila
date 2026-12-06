using Verse;

namespace Nephila
{
    public class CompCreatesWaste : ThingComp
    {
        public CompProperties_CreatesWaste Props => (CompProperties_CreatesWaste) props;

        public override void ReceiveCompSignal(string signal)
        {
            base.ReceiveCompSignal(signal);
            if (signal == "RanOutOfFuel" && parent != null && parent.Spawned && parent.Map != null && Props.wasteProduct != null && Props.wasteAmount > 0)
            {
                int remaining = Props.wasteAmount;
                int maxStack = System.Math.Max(1, Props.wasteProduct.stackLimit);
                while (remaining > 0)
                {
                    Thing product = ThingMaker.MakeThing(Props.wasteProduct);
                    product.stackCount = System.Math.Min(remaining, maxStack);
                    remaining -= product.stackCount;
                    GenPlace.TryPlaceThing(product, parent.Position, parent.Map, ThingPlaceMode.Near);
                }
            }
        }
    }
    
    public class CompProperties_CreatesWaste : CompProperties
    {
        public ThingDef wasteProduct;
        public int wasteAmount;
        
        public CompProperties_CreatesWaste()
        {
            compClass = typeof(CompCreatesWaste);
        }
    }
}
