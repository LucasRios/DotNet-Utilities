using System;
using System.Data;
using System.Diagnostics;
using System.Management;
using System.Net.Http;
using System.Threading.Tasks;

namespace SwLeMemoriaRAM
{
    /// <summary>
    /// Windows system resource monitor.
    ///
    /// Collects public IP address, CPU usage, RAM usage, and disk usage for the
    /// current machine, then upserts a row into the maquinasStatus table so a
    /// central dashboard can track the health of all monitored servers.
    ///
    /// Designed to run as a scheduled task (Windows Task Scheduler or a Windows Service).
    ///
    /// Prerequisites:
    ///   - .NET Framework 4.6.1+
    ///   - SQL Server connection string configured in App.config (SYSEntities)
    ///   - NuGet: Microsoft.VisualBasic (for ComputerInfo)
    ///   - NuGet: System.Management (for WMI queries)
    /// </summary>
    internal class Program
    {
        /// <summary>
        /// Fetches the machine's public IP address from ipinfo.io.
        /// Used as the unique identifier for the machine in maquinasStatus.
        /// </summary>
        static async Task<string> GetPublicIpAddress()
        {
            using (var client = new HttpClient())
            {
                HttpResponseMessage response = await client.GetAsync("https://ipinfo.io/ip");
                if (response.IsSuccessStatusCode)
                    return await response.Content.ReadAsStringAsync();

                throw new Exception("Falha ao obter o endereço IP público via ipinfo.io");
            }
        }

        /// <summary>
        /// Returns the percentage of RAM currently in use.
        ///
        /// Formula: (TotalPhysical - AvailableMB) / TotalPhysical * 100
        /// Uses PerformanceCounter ("Memory / Available MBytes") which reflects
        /// the Windows memory manager's view of available physical memory.
        /// </summary>
        static float GetPorcentagemMemoriaUsada()
        {
            float totalMemMB = GetTotalPhysicalMemory() / (1024f * 1024f);

            // "Available MBytes" is the amount of physical memory available to
            // processes, including standby and free memory.
            PerformanceCounter availableMemCounter = new PerformanceCounter("Memory", "Available MBytes");
            float availableMemMB = availableMemCounter.NextValue();

            float memoriaUsadaMB = totalMemMB - availableMemMB;
            return (memoriaUsadaMB / totalMemMB) * 100f;
        }

        /// <summary>
        /// Returns total physical memory in bytes using Microsoft.VisualBasic.Devices.ComputerInfo.
        /// This is the simplest cross-version way to get total RAM on .NET Framework.
        /// </summary>
        static ulong GetTotalPhysicalMemory()
        {
            return new Microsoft.VisualBasic.Devices.ComputerInfo().TotalPhysicalMemory;
        }

        static async Task Main(string[] args)
        {
            try
            {
                // --- Collect public IP ---
                string ip = await GetPublicIpAddress();

                // --- Collect CPU load via WMI ---
                // Win32_Processor.LoadPercentage returns the current CPU utilization (0–100).
                string CPU = "";
                var cpuSearcher = new ManagementObjectSearcher("SELECT * FROM Win32_Processor");
                foreach (ManagementObject obj in cpuSearcher.Get())
                {
                    CPU = obj["LoadPercentage"].ToString();
                }

                // --- Collect RAM usage ---
                string RAM = GetPorcentagemMemoriaUsada().ToString();

                // --- Collect disk usage via WMI ---
                // DriveType=3 filters for local fixed disks (excludes network, CD-ROM, etc.)
                string pctLivre = "";
                string HDTotal = "";
                string HDUsado = "";

                var hdSearcher = new ManagementObjectSearcher(
                    "SELECT * FROM Win32_LogicalDisk WHERE DriveType=3");

                foreach (ManagementObject obj in hdSearcher.Get())
                {
                    double totalGB   = Convert.ToDouble(obj["Size"]) / 1024 / 1024 / 1024;
                    double freeGB    = Convert.ToDouble(obj["FreeSpace"]) / 1024 / 1024 / 1024;
                    double usedGB    = totalGB - freeGB;
                    double freePct   = (freeGB / totalGB) * 100;

                    HDTotal  = totalGB.ToString();
                    HDUsado  = usedGB.ToString();
                    pctLivre = freePct.ToString();
                }

                // --- Upsert the row in maquinasStatus ---
                // INSERT if the IP is new, then UPDATE the metrics.
                // The connection string is read from App.config (SYSEntities).
                SYSEntities contextintegradores = new SYSEntities();

                if (contextintegradores.Database.Connection.State == ConnectionState.Closed)
                    contextintegradores.Database.Connection.Open();

                var cmd = contextintegradores.Database.Connection.CreateCommand();

                // UPSERT pattern: insert only if the IP doesn't exist yet, then update metrics.
                // Using comma as decimal separator guard (.Replace(",", ".")) for SQL compatibility.
                cmd.CommandText =
                    $"INSERT INTO maquinasStatus (IP) " +
                    $"SELECT '{ip}' WHERE NOT EXISTS (SELECT * FROM maquinasStatus WHERE ip = '{ip}'); " +
                    $"UPDATE maquinasStatus SET " +
                    $"  CPU = {CPU.Replace(",", ".")}, " +
                    $"  RAM = {RAM.Replace(",", ".")}, " +
                    $"  HDTotal = {HDTotal.Replace(",", ".")}, " +
                    $"  HDUsado = {HDUsado.Replace(",", ".")}, " +
                    $"  pctLivre = {pctLivre.Replace(",", ".")}, " +
                    $"  DtAtualizacao = GETDATE() " +
                    $"WHERE ip = '{ip}';";

                cmd.ExecuteReader();

                Console.WriteLine($"Metrics updated for IP: {ip} | CPU: {CPU}% | RAM: {RAM}% | HD livre: {pctLivre}%");
            }
            catch (Exception e)
            {
                Console.WriteLine("Erro: " + e.Message);
            }
        }
    }
}
