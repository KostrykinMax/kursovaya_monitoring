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
    /// Контроллер таблицы Meters_KURS. Реализован по образцу WebDemoApi.
    /// </summary>
    public class metersController : ApiController
    {
        private readonly KursDbEntities db = new KursDbEntities();

        // GET: api/meters
        public IHttpActionResult Getmeters()
        {
            try
            {
                var query = db.Meters_KURS
                    .Include(m => m.Apartments_KURS)
                    .Include(m => m.Resources_KURS);
                var result = query
                    .ToList()
                    .Select(m => new ResponseMeter(m))
                    .ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // GET: api/meters/5
        [ResponseType(typeof(Meters_KURS))]
        public IHttpActionResult Getmeters(int id)
        {
            Meters_KURS item = db.Meters_KURS.Find(id);
            if (item == null)
                return NotFound();
            return Ok(item);
        }

        // PUT: api/meters/5
        [ResponseType(typeof(void))]
        public IHttpActionResult Putmeters(int id, Meters_KURS item)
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
                if (!metersExists(id))
                    return NotFound();
                throw;
            }
            return StatusCode(HttpStatusCode.NoContent);
        }

        // POST: api/meters
        [ResponseType(typeof(Meters_KURS))]
        public IHttpActionResult Postmeters(Meters_KURS item)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            db.Meters_KURS.Add(item);
            db.SaveChanges();
            return CreatedAtRoute("DefaultApi", new { id = item.Id }, item);
        }

        // DELETE: api/meters/5
        [ResponseType(typeof(Meters_KURS))]
        public IHttpActionResult Deletemeters(int id)
        {
            Meters_KURS item = db.Meters_KURS.Find(id);
            if (item == null)
                return NotFound();

            db.Meters_KURS.Remove(item);
            db.SaveChanges();
            return Ok(item);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                db.Dispose();
            base.Dispose(disposing);
        }

        private bool metersExists(int id)
        {
            return db.Meters_KURS.Count(e => e.Id == id) > 0;
        }
    }
}
