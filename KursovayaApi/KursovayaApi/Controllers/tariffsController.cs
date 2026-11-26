using System;
using System.Data;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Web.Http;
using System.Web.Http.Description;
using KursovayaApi.Entities;
using KursovayaApi.Models;

namespace KursovayaApi.Controllers
{
    /// <summary>
    /// Контроллер таблицы Tariffs_KURS. Реализован по образцу WebDemoApi.
    /// </summary>
    public class tariffsController : ApiController
    {
        private readonly KursDbEntities db = new KursDbEntities();

        // GET: api/tariffs
        public IHttpActionResult Gettariffs()
        {
            try
            {
                var query = db.Tariffs_KURS
                    .Include(t => t.Resources_KURS);
                var result = query
                    .ToList()
                    .Select(t => new ResponseTariff(t))
                    .ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // GET: api/tariffs/5
        [ResponseType(typeof(Tariffs_KURS))]
        public IHttpActionResult Gettariffs(int id)
        {
            Tariffs_KURS item = db.Tariffs_KURS.Find(id);
            if (item == null)
                return NotFound();
            return Ok(item);
        }

        // PUT: api/tariffs/5
        [ResponseType(typeof(void))]
        public IHttpActionResult Puttariffs(int id, Tariffs_KURS item)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);
            if (id != item.Id)
                return BadRequest();

            db.Entry(item).State = System.Data.Entity.EntityState.Modified;
            try
            {
                db.SaveChanges();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!tariffsExists(id))
                    return NotFound();
                throw;
            }
            return StatusCode(HttpStatusCode.NoContent);
        }

        // POST: api/tariffs
        [ResponseType(typeof(Tariffs_KURS))]
        public IHttpActionResult Posttariffs(Tariffs_KURS item)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            db.Tariffs_KURS.Add(item);
            db.SaveChanges();
            return CreatedAtRoute("DefaultApi", new { id = item.Id }, item);
        }

        // DELETE: api/tariffs/5
        [ResponseType(typeof(Tariffs_KURS))]
        public IHttpActionResult Deletetariffs(int id)
        {
            Tariffs_KURS item = db.Tariffs_KURS.Find(id);
            if (item == null)
                return NotFound();

            db.Tariffs_KURS.Remove(item);
            db.SaveChanges();
            return Ok(item);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                db.Dispose();
            base.Dispose(disposing);
        }

        private bool tariffsExists(int id)
        {
            return db.Tariffs_KURS.Count(e => e.Id == id) > 0;
        }
    }
}
