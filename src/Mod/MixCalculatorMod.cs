using MelonLoader;

[assembly: MelonInfo(typeof(MixCalculator.MixCalculatorMod), "Mix Calculator", "1.1.1", "Mix Calculator")]
[assembly: MelonGame("TVGS", "Schedule I")]

namespace MixCalculator
{
    public sealed class MixCalculatorMod : MelonMod
    {
        public override void OnUpdate() => MixCalculatorApp.Current?.Tick();
    }
}
