using System;
using System.Diagnostics;
using DocScanExample.Models;
using Microsoft.AspNetCore.Mvc;
using Yoti.Auth.DocScan;
using Yoti.Auth.DocScan.Session.Retrieve;

namespace DocScanExample.Controllers
{
    public class IdVerifyController : Controller
    {
        private readonly DocScanClient _client;

        public IdVerifyController()
        {
            _client = HomeController.GetDocScanClient();
        }

        public IActionResult Updates()
        {
            return View();
        }

        public IActionResult Success()
        {
            string sessionId = TempData["sessionId"].ToString();
            TempData.Keep("sessionId");

            GetSessionResult getSessionResult = _client.GetSession(sessionId);

            try
            {
                ViewBag.TrackedDevices = _client.GetTrackedDevices(sessionId);
            }
            catch (Exception ex)
            {
                ViewBag.TrackedDevicesError = ex.GetBaseException().Message;
            }

            return View(getSessionResult);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteTrackedDevices(string sessionId)
        {
            try
            {
                _client.DeleteTrackedDevices(sessionId);
                TempData["trackedDevicesDeleted"] = true;
            }
            catch (Exception ex)
            {
                TempData["trackedDevicesDeleteError"] = ex.GetBaseException().Message;
            }

            return RedirectToAction(nameof(Success));
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
