using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;

namespace PCMAXX
{
    public enum StepState { Waiting, Good, Unsure, Bad }

    // Bağlantı testinin bir adımı
    public sealed class NetworkStep
    {
        public string Name { get; set; }
        public string Text { get; set; }
        public StepState State;
        public ImageSource Icon { get { return Icons.Get(State == StepState.Good ? "check" : State == StepState.Bad ? "error" : State == StepState.Unsure ? "warning" : "clock"); } }
    }

    public sealed class NetworkResult
    {
        public readonly List<NetworkStep> Steps = new List<NetworkStep>();
        public string Summary = "";
        public bool Good;
    }

    public sealed class DnsServer
    {
        public string Name { get; set; }
        public string Address { get; set; }
        public bool Current;                       // Bilgisayar şu an bunu kullanıyor
        public double? Time;                       // Ortanca yanıt süresi, ms; null: yanıt yok
        public int Failed;                         // Yanıtsız kalan soru sayısı
        public double Share { get; set; }          // En yavaşa göre çubuğun uzunluğu
        public bool Fastest { get; set; }

        public string Detail { get { return Address + (Current ? "  ·  " + Lang.T("şu an kullanılan") : "") + (Failed > 0 && Time != null ? "  ·  " + Lang.T("{0} soru yanıtsız", Failed) : ""); } }
        public string TimeText { get { return Time == null ? Lang.T("Yanıt yok") : Lang.T("{0} ms", Time.Value.ToString("0.#", Lang.Culture)); } }
    }

    public sealed class Connection
    {
        public string Address = "";
        public int Port, Process;
    }

    // Bir programın açık bağlantıları
    public sealed class ProgramConnections
    {
        public string Name { get; set; }
        public ImageSource Icon { get; set; }
        public List<Connection> Connections = new List<Connection>();

        public string CountText { get { return Lang.T("{0} bağlantı", Connections.Count); } }
        public string Detail
        {
            get
            {
                List<string> places = Connections.Select(c => (c.Address.Contains(":") ? "[" + c.Address + "]" : c.Address) + ":" + c.Port).Distinct().ToList();
                return string.Join(", ", places.Take(6)) + (places.Count > 6 ? " " + Lang.T("ve {0} adres daha", places.Count - 6) : "");
            }
        }
    }
}
