using System;
using System.Collections.Generic;
using System.Linq;

class Program
{
    // Наш декоратор
    public interface IReport { string Generate(); }

    public class SalesReport : IReport
    {
        public string Generate()
        {
            var t = DateTime.Today;
            // CSV: date,item,amount
            return "date,item,amount\n" + string.Join("\n", new[]
            {
                $"{t.AddDays(-5):yyyy-MM-dd},Monitor,220",
                $"{t.AddDays(-3):yyyy-MM-dd},Mouse,40",
                $"{t.AddDays(-2):yyyy-MM-dd},Keyboard,120",
                $"{t.AddDays(-1):yyyy-MM-dd},Laptop,990"
            });
        }
    }

    public class UserReport : IReport
    {
        public string Generate()
        {
            var t = DateTime.Today;
            // CSV: registered,name,role
            return "registered,name,role\n" + string.Join("\n", new[]
            {
                $"{t.AddDays(-100):yyyy-MM-dd},Mark,admin",
                $"{t.AddDays(-60):yyyy-MM-dd},Lana,customer",
                $"{t.AddDays(-10):yyyy-MM-dd},Eva,manager"
            });
        }
    }

    public abstract class ReportDecorator : IReport
    {
        protected readonly IReport Inner;
        protected ReportDecorator(IReport inner) { Inner = inner; }
        public virtual string Generate() => Inner.Generate();
    }

    static List<string[]> ParseCsv(string csv)
    { var lines = csv.Split('\n', StringSplitOptions.RemoveEmptyEntries); return lines.Select(l => l.Split(',')).ToList(); }
    static string ToCsv(List<string[]> rows) => string.Join("\n", rows.Select(r => string.Join(",", r)));

    public class DateFilterDecorator : ReportDecorator
    {
        private readonly DateTime _from,_to;
        public DateFilterDecorator(IReport r, DateTime from, DateTime to):base(r){_from=from.Date;_to=to.Date;}
        public override string Generate()
        {
            var rows = ParseCsv(base.Generate()); if(rows.Count==0) return base.Generate();
            var head = rows[0]; var body = rows.Skip(1);
            var dateIdx = Array.FindIndex(head,h=>h.Equals("date",StringComparison.OrdinalIgnoreCase)||h.Equals("registered",StringComparison.OrdinalIgnoreCase));
            if(dateIdx<0) return base.Generate();
            var filtered = body.Where(r=>DateTime.TryParse(r[dateIdx],out var d)&&d.Date>=_from&&d.Date<=_to).ToList();
            var res = new List<string[]>{head}; res.AddRange(filtered); return ToCsv(res);
        }
    }

    public class SortingDecorator : ReportDecorator
    {
        private readonly string _by; private readonly bool _desc;
        public SortingDecorator(IReport r,string by,bool desc=false):base(r){_by=by;_desc=desc;}
        public override string Generate()
        {
            //Простейший алгоритм сортировки по строковому полю(не знаю зачем, но почему нет)
            var rows = ParseCsv(base.Generate()); if(rows.Count<=1) return base.Generate();
            var head = rows[0];
            int idx = Array.FindIndex(head, h => h.Equals(_by, StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return base.Generate();
            var ordered = _desc
                ? rows.Skip(1).OrderByDescending(r => r[idx], StringComparer.OrdinalIgnoreCase)
                : rows.Skip(1).OrderBy(r => r[idx], StringComparer.OrdinalIgnoreCase);
            var res = new List<string[]> { head };
            res.AddRange(ordered);
            return ToCsv(res);
        }
    }

    public class CsvExportDecorator : ReportDecorator
    { public CsvExportDecorator(IReport r):base(r){} public override string Generate()=>"CSV Export:\n"+base.Generate(); }
    public class PdfExportDecorator : ReportDecorator
    { public PdfExportDecorator(IReport r):base(r){} public override string Generate()=>"PDF Export:\n"+base.Generate(); }
    public class MinAmountFilterDecorator : ReportDecorator
    {
        private readonly double _min; public MinAmountFilterDecorator(IReport r,double min):base(r){_min=min;}
        public override string Generate(){var rows=ParseCsv(base.Generate()); if(rows.Count==0) return base.Generate(); var head=rows[0]; var body=rows.Skip(1); var idx=Array.FindIndex(head,h=>h.Equals("amount",StringComparison.OrdinalIgnoreCase)); if(idx<0) return base.Generate(); var filtered=body.Where(r=>double.TryParse(r[idx],out var a)&&a>=_min).ToList(); var res=new List<string[]>{head}; res.AddRange(filtered); return ToCsv(res);} }

    //Минимальный Адаптер исходя из требований
    public interface IInternalDeliveryService
    {
        void DeliverOrder(string orderId);
        string GetDeliveryStatus(string orderId);
        double CalculateCost(double weightKg, string region);
    }

    public class InternalDeliveryService : IInternalDeliveryService
    {
        public void DeliverOrder(string orderId)=>Console.WriteLine($"[Internal] Deliver {orderId}");
        public string GetDeliveryStatus(string orderId)=>$"[Internal] {orderId}: in transit";
        public double CalculateCost(double w,string region)=>Math.Round(5+w*2*(region=="remote"?1.5:1),2);
    }

    public class ExternalLogisticsServiceA
    { public void ShipItem(int id)=>Console.WriteLine($"[A] Ship #{id}"); public string TrackShipment(int id)=>$"[A] Track #{id}"; }
    public class ExternalLogisticsServiceB
    { public void SendPackage(string info)=>Console.WriteLine($"[B] Send {info}"); public string CheckPackageStatus(string info)=>$"[B] Status {info}"; }
    public class ExternalLogisticsServiceC
    { public void Dispatch(string payload)=>Console.WriteLine($"[C] Dispatch {payload}"); public string Query(string code)=>$"[C] Query {code}: delivered"; }

    public class LogisticsAdapterA : IInternalDeliveryService
    {
        private readonly ExternalLogisticsServiceA _a; public LogisticsAdapterA(ExternalLogisticsServiceA a){_a=a;}
        public void DeliverOrder(string orderId){ try{ _a.ShipItem(int.Parse(orderId)); } catch(Exception e){ Console.Error.WriteLine($"[A] Deliver error: {e.Message}"); } }
        public string GetDeliveryStatus(string orderId){ try{ return _a.TrackShipment(int.Parse(orderId)); } catch(Exception e){ return $"[A] Status error: {e.Message}"; } }
        public double CalculateCost(double w,string region)=>Math.Round(3+w*2.5,2);
    }

    public class LogisticsAdapterB : IInternalDeliveryService
    {
        private readonly ExternalLogisticsServiceB _b; public LogisticsAdapterB(ExternalLogisticsServiceB b){_b=b;}
        public void DeliverOrder(string orderId){ try{ _b.SendPackage($"order:{orderId}"); } catch(Exception e){ Console.Error.WriteLine($"[B] Deliver error: {e.Message}"); } }
        public string GetDeliveryStatus(string orderId){ try{ return _b.CheckPackageStatus($"order:{orderId}"); } catch(Exception e){ return $"[B] Status error: {e.Message}"; } }
        public double CalculateCost(double w,string region)=>Math.Round(4*(region=="international"?2:1)+w*1.8,2);
    }

    public class LogisticsAdapterC : IInternalDeliveryService
    {
        private readonly ExternalLogisticsServiceC _c; public LogisticsAdapterC(ExternalLogisticsServiceC c){_c=c;}
        public void DeliverOrder(string orderId){ try{ _c.Dispatch(orderId); } catch(Exception e){ Console.Error.WriteLine($"[C] Deliver error: {e.Message}"); } }
        public string GetDeliveryStatus(string orderId){ try{ return _c.Query(orderId); } catch(Exception e){ return $"[C] Status error: {e.Message}"; } }
        public double CalculateCost(double w,string region)=>Math.Round(2+(w*1000)/500.0,2);
    }

    public static class DeliveryServiceFactory
    {
        public static IInternalDeliveryService Get(string type)=>type switch
        {
            "Internal"=>new InternalDeliveryService(),
            "DHL"=>new LogisticsAdapterA(new ExternalLogisticsServiceA()),
            "FedEx"=>new LogisticsAdapterB(new ExternalLogisticsServiceB()),
            "CDEK"=>new LogisticsAdapterC(new ExternalLogisticsServiceC()),
            _=>throw new ArgumentException("Unknown service type")
        };
    }

    public static void Main(string[] args)
    {
        // Отчет по продажам: фильтр по дате, мин. сумма, сортировка по сумме (desc), экспорт CSV
        IReport sales = new SalesReport();
        sales = new DateFilterDecorator(sales, DateTime.Today.AddDays(-4), DateTime.Today);
        sales = new MinAmountFilterDecorator(sales, 50);
        sales = new SortingDecorator(sales, "amount", desc:true);
        sales = new CsvExportDecorator(sales);
        Console.WriteLine("-- Sales Report --\n" + sales.Generate());

        // Отчет по пользователям: сортировка по дате регистрации, экспорт в PDF
        IReport users = new UserReport();
        users = new SortingDecorator(users, "registered");
        users = new PdfExportDecorator(users);
        Console.WriteLine("\n-- User Report --\n" + users.Generate());

        // Логистика: выбор службы через фабрику + стоимость
        Console.WriteLine("\n-- Logistics --");
        foreach(var t in new[]{"Internal","DHL","FedEx","CDEK"})
        {
            var svc = DeliveryServiceFactory.Get(t);
            svc.DeliverOrder("12345");
            Console.WriteLine(svc.GetDeliveryStatus("12345"));
            Console.WriteLine($"Cost: {svc.CalculateCost(2.5, t=="FedEx"?"international":"local")}");
        }
    }
}