using System.Collections.Concurrent;
using CityCli.Commands;
using Xunit;

namespace CityCli.Tests;

public class OnlineRtcCommandTests
{
    /// <summary>Takes the long line out of what a copy tells, as a person would.</summary>
    static Action<string> Carries(BlockingCollection<string> to) => said => { if (said.StartsWith("The offer") || said.StartsWith("The answer")) to.Add(said.Split('\n')[1]); };

    [Fact]
    public void Two_copies_send_each_other_packets_once_the_offer_and_the_answer_are_carried_across()
    {
        if (!(OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() && System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64)) return;   // where Rtc/ brings libdatachannel
        BlockingCollection<string> toAnswer = [], toOffer = [];
        var answers = Task.Run(() => RtcCommand.Run(["answer", "--seconds", "0.5"], toAnswer.Take, Carries(toOffer)));
        var (text, code) = RtcCommand.Run(["offer", "--seconds", "0.5"], toOffer.Take, Carries(toAnswer));
        Assert.True(code == 0 && answers.Result.Item2 == 0, text + "\n" + answers.Result.Item1);
        foreach (var said in new[] { text, answers.Result.Item1 })
        {
            Assert.Contains(" host", said);
            Assert.Contains(" 0 got lost, 0 came after a later one, 0 were wrong", said);
            Assert.Matches(@"Of the other's 1[3-6], 1[3-6] came whole", said);
        }
    }

    [Fact]
    public void A_line_that_is_no_offer_is_refused()
    {
        var e = Assert.Throws<CliError>(() => RtcCommand.Run(["answer"], () => "not an offer!", _ => { }));
        Assert.Contains("no offer", e.Message);
        Assert.Contains("neither offer nor answer", Assert.Throws<CliError>(() => RtcCommand.Run(["maybe"], () => "", _ => { })).Message);
    }
}
