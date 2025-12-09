using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using static ВМП_1Декабря.Program2;

//surplus_of_employee
//small_warehouse
//lack_of_orders
//lack_of_couriers
//lack_of_bakers
//perfect_balance

namespace ВМП_1Декабря
{
    internal class Program2
    {

        class OrderQueue
        {
            private Queue<Order> queue = new();

            public event Action<Order> OrderAdded;
            public event Action<Order> OrderRemoved;

            public void Enqueue(Order order)
            {
                lock (queue)
                {
                    queue.Enqueue(order);
                }
                OrderAdded?.Invoke(order);
            }

            public int Count()
            {
                return queue.Count;
            }

            public Order Get()
            {
                return queue.Peek();
            }

            public bool Contains(Order order)
            {
                if (queue.Contains(order)) return true;

                return false;

            }

            public bool Empty()
            {
                if (queue.Count != 0)
                    return false;

                return true;
            }

            public Order Dequeue()
            {
                Order order;
                lock (queue)
                {
                    order = queue.Dequeue();
                }
                OrderRemoved?.Invoke(order);

                return order;
            }
        }

        static OrderQueue queue = new();
        static PizzeriaConfig config;
        static OrderQueue courQueue = new();
        static OrderQueue warehouseQueue = new();

        public static async Task main()
        {
            string jsonString = File.ReadAllText("D:\\Лабы\\ВМП_1Декабря\\ВМП_1Декабря\\perfect_balance.json");

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            config = JsonSerializer.Deserialize<PizzeriaConfig>(jsonString, options);

            //printInfo(in config);

            queue = new OrderQueue();
            courQueue = new OrderQueue();
            warehouseQueue = new OrderQueue();
            Analytics.BakerOrders = new List<int>();
            Analytics.CourierOrders = new List<int>();

            queue.OrderAdded += BakerWork;
            courQueue.OrderAdded += CourierWork;
            warehouseQueue.OrderAdded += WarehouseWork;

            StartShift(config).Wait();

            while (config.Bakers.Any(baker => baker.Working) || config.Couriers.Any(c => c.Working))
            {
                Task.Delay(100).Wait();
            }

            AnalyzeShift();
        }

        static Order CreateOrderFromTemplate(Order template, int newId)
        {
            return new Order
            {
                Id = newId,
                CustomerName = template.CustomerName,
                PizzaType = template.PizzaType,
                CookingTime = template.CookingTime,
                OrderTime = DateTime.Now,
                DeadlineTime = DateTime.Now.AddMilliseconds(config.PizzeriaSettings.MaxOrderTimeMinutes * 70),
                ActualDeliveryTime = DateTime.MinValue,
                IsFree = false,
                BakerId = template.BakerId,
                CourierId = template.CourierId
            };
        }

        static async Task StartShift(PizzeriaConfig config)
        {
            int nextOrderId = 1;
            Random rand = new Random();

            while (true)
            {
                await Task.Delay(rand.Next(5, 30) * 100);

                Order template = config.Orders[nextOrderId - 1];

                Order newOrder = CreateOrderFromTemplate(template, nextOrderId);
                nextOrderId++;

                queue.Enqueue(newOrder);
                Console.WriteLine($"Создан заказ #{newOrder.Id}: {newOrder.CustomerName} - {newOrder.PizzaType}");

                if (nextOrderId == config.Orders.Count + 1) break;
            }
        }

        static void CourierWork(Order order)
        {
            if (!courQueue.Contains(order)) return;

            for (int i = 0; i < config.Couriers.Count; i++)
            {
                Courier courier = config.Couriers[i];

                if (!courier.Working && courier.OrderCount < courier.TrunkCapacity)
                {
                    while (Analytics.CourierOrders.Count <= i)
                        Analytics.CourierOrders.Add(0);
                    Analytics.CourierOrders[i]++;

                    courier.OrderCount++;
                    Order deliveredOrder = courQueue.Dequeue();
                    if (!courQueue.Empty())
                    {
                        CourierWork(courQueue.Get());
                    }
                    courier.Working = true;
                    int timeNeeded = (int)(courier.DeliveryTimeMinutes.Min + (courier.OrderCount * courier.DeliveryTimeMinutes.Coef));

                    int indx = i;
                    int asyncTimeNeeded = timeNeeded;
                    Order asyncOrder = order;
                    Courier asyncCour = courier;

                    if (config.Couriers.All(c => c.Working == true) && !courQueue.Empty())
                    {
                        Analytics.HadWaitingCouriers = true;
                    }

                    Task.Run(async () =>
                    {
                        Console.WriteLine($"Order {asyncOrder.Id} has been taken from warehouse by courier {indx}!");
                        await Task.Delay(asyncTimeNeeded * 100);

                        deliveredOrder.ActualDeliveryTime = DateTime.Now;
                        if (deliveredOrder.IsLate()) deliveredOrder.IsFree = true;
                        Console.WriteLine($"Courier {indx} delivered order {asyncOrder.Id}!");

                        await Task.Delay(courier.DeliveryTimeMinutes.Min * 100);

                        Console.WriteLine($"Courier {indx} has come back!");
                        courier.Working = false;
                        courier.OrderCount = 0;
                        config.Orders[asyncOrder.Id - 1] = deliveredOrder;
                    });
                    break;
                }
            }
        }

        static async void WarehouseWork(Order order)
        {
            while (!warehouseQueue.Contains(order) || !config.Couriers.Any(c => c.Working == false))
            {
                await Task.Delay(100);
            }

            Analytics.UpdateWarehouseUsage(warehouseQueue.Count());

            courQueue.Enqueue(order);
            warehouseQueue.Dequeue();
        }

        static void BakerWork(Order order)
        {
            if (!queue.Contains(order)) return;

            for (int i = 0; i < config.Bakers.Count; i++)
            {
                Baker baker = config.Bakers[i];

                if (!baker.Working)
                {
                    while (Analytics.BakerOrders.Count <= i)
                        Analytics.BakerOrders.Add(0);
                    Analytics.BakerOrders[i]++;

                    Order warehouseOrder = (queue.Dequeue());
                    baker.Working = true;
                    int timeNeeded = (int)(order.CookingTime / baker.Efficiency) * 100;

                    int indx = i;
                    int asyncTimeNeeded = timeNeeded;
                    Order asyncOrder = order;
                    Baker asyncBaker = baker;

                    if (config.Bakers.All(b => b.Working) && !queue.Empty())
                    {
                        Analytics.HadWaitingOrders = true;
                    }

                    Task.Run(async () =>
                    {
                        Console.WriteLine($"Baker {indx} is cooking order {asyncOrder.Id}!");
                        await Task.Delay(asyncTimeNeeded);

                        Console.WriteLine($"Baker {indx} has made order {asyncOrder.Id}!");
                        while (config.PizzeriaSettings.WarehouseCapacity <= warehouseQueue.Count())
                        {
                            await Task.Delay(100);
                        }
                        Console.WriteLine($"Baker {indx} transported order {order.Id} to the warehouse!");
                        warehouseQueue.Enqueue(warehouseOrder);
                        await Task.Delay(100);
                        Console.WriteLine($"Baker {indx} is resting!");
                        asyncBaker.Working = false;
                    });
                    break;
                }
            }
        }


        static void AnalyzeShift()
        {
            Console.WriteLine("\n" + new string('=', 50));
            Console.WriteLine("Shift Analyze");
            Console.WriteLine(new string('=', 50));

            AnalyzeBakers();

            AnalyzeCouriers();

            AnalyzeWarehouse();

            AnalyzeOrders();

            AnalyzeTimeStatistics();
        }

        static void AnalyzeBakers()
        {
            Console.WriteLine("\nBakers analyze");

            var zeroBakers = config.Bakers.Where((b, i) => Analytics.BakerOrders.Count <= i || Analytics.BakerOrders[i] == 0).ToList();

            if (zeroBakers.Any())
            {
                foreach (var baker in zeroBakers)
                {
                    Console.WriteLine($"Fire baker: {baker.Name} - didnt make any orders");
                }
                return;
            }

            if (Analytics.HadWaitingOrders)
            {
                Console.WriteLine("Hire new baker - sometimes orders was waiting for bakers");
            }
            else
            {
                Console.WriteLine("Baker amount is optimal");
            }
        }

        static void AnalyzeCouriers()
        {
            Console.WriteLine("\nCouriers analyze");

            var zeroCouriers = config.Couriers.Where((c, i) => Analytics.CourierOrders.Count <= i || Analytics.CourierOrders[i] == 0).ToList();

            if (zeroCouriers.Any())
            {
                foreach (var courier in zeroCouriers)
                {
                    Console.WriteLine($"Fire courier: {courier.Name} - didnt deliver any orders");
                }
                return;
            }

            if (Analytics.HadWaitingCouriers)
            {
                Console.WriteLine("Hire new courier - sometimes pizzas was waiting for couriers");
            }
            else
            {
                Console.WriteLine("Couriers amount is optimal");
            }
        }

        static void AnalyzeWarehouse()
        {
            Console.WriteLine("\nWarehouse analyze");

            double usagePercentage = (double)Analytics.MaxWarehouseUsage / config.PizzeriaSettings.WarehouseCapacity;

            if (usagePercentage > 0.9)
            {
                Console.WriteLine($"Expand warehouse - max usage was: {Analytics.MaxWarehouseUsage}/{config.PizzeriaSettings.WarehouseCapacity}");
            }
            else if (usagePercentage < 0.3)
            {
                Console.WriteLine($"Decrease warehouse size - max usage was: {Analytics.MaxWarehouseUsage}/{config.PizzeriaSettings.WarehouseCapacity}");
            }
            else
            {
                Console.WriteLine($"Warehouse size is oprimal - max usage was: {Analytics.MaxWarehouseUsage}/{config.PizzeriaSettings.WarehouseCapacity}");
            }
        }

        static void AnalyzeOrders()
        {
            Console.WriteLine("\nOrders analyze");

            bool bakersOptimal = !config.Bakers.Where((b, i) => Analytics.BakerOrders.Count <= i || Analytics.BakerOrders[i] == 0).Any() && !Analytics.HadWaitingOrders;
            bool couriersOptimal = !config.Couriers.Where((c, i) => Analytics.CourierOrders.Count <= i || Analytics.CourierOrders[i] == 0).Any() && !Analytics.HadWaitingCouriers;
            bool bakersCanHandleMore = !Analytics.HadWaitingOrders;
            bool couriersCanHandleMore = !Analytics.HadWaitingCouriers;

            if (bakersCanHandleMore && couriersCanHandleMore)
            {
                Console.WriteLine("Increase orders amount");
            }
            else if (bakersOptimal && couriersOptimal)
            {
                Console.WriteLine("Optimal orders amount");
            }
            else
            {
                Console.WriteLine("Decrease orders amount");
            }
        }

        static void AnalyzeTimeStatistics()
        {
            Console.WriteLine("\n" + new string('=', 50));
            Console.WriteLine("Time Analyze");
            Console.WriteLine(new string('=', 50));

            var completedOrders = config.Orders.Where(o => o.ActualDeliveryTime > DateTime.MinValue).ToList();

            if (completedOrders.Any())
            {
                double averageTime = completedOrders.Average(o => o.GetTotalTime().TotalMilliseconds / 100);
                int lateOrders = completedOrders.Count(o => o.IsLate());
                int freeOrders = completedOrders.Count(o => o.IsFree);

                Console.WriteLine($"Average delivery time: {averageTime:F1} minutes");
                Console.WriteLine($"Late orders: {lateOrders}/{completedOrders.Count} ({lateOrders * 100.0 / completedOrders.Count:F1}%)");
                Console.WriteLine($"Free orders: {freeOrders}/{completedOrders.Count}");

                var longestOrder = completedOrders.OrderByDescending(o => o.GetTotalTime()).First();
                Console.WriteLine($"Longest order: #{longestOrder.Id} - {longestOrder.GetTotalTime().TotalMilliseconds / 100:F1} minutes");
            }
            else
            {
                Console.WriteLine("No completed orders for time analysis");
            }
        }

        static void printInfo(in PizzeriaConfig config)
        {
            Console.WriteLine("=== НАСТРОЙКИ ПИЦЦЕРИИ ===");
            Console.WriteLine($"Вместимость склада: {config.PizzeriaSettings.WarehouseCapacity}");
            Console.WriteLine($"Макс. время заказа (мин): {config.PizzeriaSettings.MaxOrderTimeMinutes}");
            Console.WriteLine($"Длительность смены (мин): {config.PizzeriaSettings.WorkShiftDurationMinutes}");
            Console.WriteLine();

            // Вывод информации о пекарях
            Console.WriteLine("=== ПЕКАРИ ===");
            foreach (var baker in config.Bakers)
            {
                Console.WriteLine($"ID: {baker.Id}");
                Console.WriteLine($"  Имя: {baker.Name}");
                Console.WriteLine($"  Опыт: {baker.ExperienceYears} года(лет)");
                Console.WriteLine($"  Эффективность: {baker.Efficiency}");
                Console.WriteLine();
            }

            // Вывод информации о курьерах
            Console.WriteLine("=== КУРЬЕРЫ ===");
            foreach (var courier in config.Couriers)
            {
                Console.WriteLine($"ID: {courier.Id}");
                Console.WriteLine($"  Имя: {courier.Name}");
                Console.WriteLine($"  Транспорт: {courier.VehicleType}");
                Console.WriteLine($"  Вместимость: {courier.TrunkCapacity} пицц");
                if (courier.DeliveryTimeMinutes != null)
                {
                    Console.WriteLine($"  Время доставки: мин {courier.DeliveryTimeMinutes.Min}, коэф {courier.DeliveryTimeMinutes.Coef}");
                }
                Console.WriteLine();
            }

            // Вывод информации о заказах
            Console.WriteLine("=== ЗАКАЗЫ ===");
            foreach (var order in config.Orders)
            {
                Console.WriteLine($"ID: {order.Id}");
                Console.WriteLine($"  Клиент: {order.CustomerName}");
                Console.WriteLine($"  Пицца: {order.PizzaType}");
                Console.WriteLine($"  Время заказа: {order.OrderTime}");
                Console.WriteLine();
            }

            // Сводная статистика
            Console.WriteLine("=== СВОДНАЯ СТАТИСТИКА ===");
            Console.WriteLine($"Всего пекарей: {config.Bakers.Count}");
            Console.WriteLine($"Всего курьеров: {config.Couriers.Count}");
            Console.WriteLine($"Всего заказов: {config.Orders.Count}");
            return;
        }

        static class Analytics
        {
            public static int MaxWarehouseUsage { get; set; } = 0;
            public static List<int> BakerOrders { get; set; } = new List<int>();
            public static List<int> CourierOrders { get; set; } = new List<int>();
            public static bool HadWaitingOrders { get; set; } = false;
            public static bool HadWaitingCouriers { get; set; } = false;

            public static void UpdateWarehouseUsage(int currentCount)
            {
                if (currentCount > MaxWarehouseUsage)
                    MaxWarehouseUsage = currentCount;
            }
        }

        public class PizzeriaConfig
        {
            public PizzeriaSettings PizzeriaSettings { get; set; }
            public List<Baker> Bakers { get; set; }
            public List<Courier> Couriers { get; set; }
            public List<Order> Orders { get; set; }
        }

        public class PizzeriaSettings
        {
            public int WarehouseCapacity { get; set; }
            public int MaxOrderTimeMinutes { get; set; }
            public int WorkShiftDurationMinutes { get; set; }
        }

        public class Baker
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public int ExperienceYears { get; set; }
            public double Efficiency { get; set; }
            public bool Working { get; set; }
        }

        public class Courier
        {
            public int Id { get; set; }
            public string Name { get; set; }
            public string VehicleType { get; set; }
            public int TrunkCapacity { get; set; }
            public DeliveryTime DeliveryTimeMinutes { get; set; }
            public bool Working { get; set; }
            public int OrderCount { get; set; }
        }

        public class DeliveryTime
        {
            public int Min { get; set; }
            public int Coef { get; set; }
        }

        public class Order
        {
            public int Id { get; set; }
            public string CustomerName { get; set; }
            public string PizzaType { get; set; }
            public int CookingTime { get; set; }
            public DateTime OrderTime { get; set; }
            public DateTime DeadlineTime { get; set; }
            public DateTime ActualDeliveryTime { get; set; }
            public bool IsFree { get; set; }
            public int BakerId { get; set; }
            public int CourierId { get; set; }

            public TimeSpan GetTotalTime()
            {
                return ActualDeliveryTime - OrderTime;
            }

            public bool IsLate()
            {
                return ActualDeliveryTime > DeadlineTime;
            }
        }
    }
}
