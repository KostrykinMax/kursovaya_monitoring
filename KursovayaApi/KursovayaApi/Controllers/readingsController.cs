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
    /// Контроллер таблицы Readings_KURS. Реализован по образцу WebDemoApi.
    /// </summary>
    public class readingsController : ApiController
    {
        private readonly KursDbEntities db = new KursDbEntities();

        // GET: api/readings
        public IHttpActionResult Getreadings()
        {
            try
            {
                var query = db.Readings_KURS
                    .Include(rd => rd.Meters_KURS.Apartments_KURS)
                    .Include(rd => rd.Meters_KURS.Resources_KURS);
                var result = query
                    .ToList()
                    .Select(rd => new ResponseReading(rd))
                    .ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // GET: api/readings/5
        [ResponseType(typeof(Readings_KURS))]
        public IHttpActionResult Getreadings(int id)
        {
            Readings_KURS item = db.Readings_KURS.Find(id);
            if (item == null)
                return NotFound();
            return Ok(item);
        }

        // PUT: api/readings/5
        [ResponseType(typeof(void))]
        public IHttpActionResult Putreadings(int id, Readings_KURS item)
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
                if (!readingsExists(id))
                    return NotFound();
                throw;
            }
            return StatusCode(HttpStatusCode.NoContent);
        }

        // POST: api/readings
        [ResponseType(typeof(Readings_KURS))]
        public IHttpActionResult Postreadings(Readings_KURS item)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            db.Readings_KURS.Add(item);
            db.SaveChanges();
            return CreatedAtRoute("DefaultApi", new { id = item.Id }, item);
        }

        // DELETE: api/readings/5
        [ResponseType(typeof(Readings_KURS))]
        public IHttpActionResult Deletereadings(int id)
        {
            Readings_KURS item = db.Readings_KURS.Find(id);
            if (item == null)
                return NotFound();

            db.Readings_KURS.Remove(item);
            db.SaveChanges();
            return Ok(item);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                db.Dispose();
            base.Dispose(disposing);
        }

        private bool readingsExists(int id)
        {
            return db.Readings_KURS.Count(e => e.Id == id) > 0;
        }
    }
}
