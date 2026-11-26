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
    /// Контроллер таблицы Apartments_KURS. Реализован по образцу WebDemoApi.
    /// </summary>
    public class apartmentsController : ApiController
    {
        private readonly KursDbEntities db = new KursDbEntities();

        // GET: api/apartments
        public IHttpActionResult Getapartments()
        {
            try
            {
                var query = db.Apartments_KURS;
                var result = query
                    .ToList()
                    .Select(a => new ResponseApartment(a))
                    .ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // GET: api/apartments/5
        [ResponseType(typeof(Apartments_KURS))]
        public IHttpActionResult Getapartments(int id)
        {
            Apartments_KURS item = db.Apartments_KURS.Find(id);
            if (item == null)
                return NotFound();
            return Ok(item);
        }

        // PUT: api/apartments/5
        [ResponseType(typeof(void))]
        public IHttpActionResult Putapartments(int id, Apartments_KURS item)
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
                if (!apartmentsExists(id))
                    return NotFound();
                throw;
            }
            return StatusCode(HttpStatusCode.NoContent);
        }

        // POST: api/apartments
        [ResponseType(typeof(Apartments_KURS))]
        public IHttpActionResult Postapartments(Apartments_KURS item)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            db.Apartments_KURS.Add(item);
            db.SaveChanges();
            return CreatedAtRoute("DefaultApi", new { id = item.Id }, item);
        }

        // DELETE: api/apartments/5
        [ResponseType(typeof(Apartments_KURS))]
        public IHttpActionResult Deleteapartments(int id)
        {
            Apartments_KURS item = db.Apartments_KURS.Find(id);
            if (item == null)
                return NotFound();

            db.Apartments_KURS.Remove(item);
            db.SaveChanges();
            return Ok(item);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                db.Dispose();
            base.Dispose(disposing);
        }

        private bool apartmentsExists(int id)
        {
            return db.Apartments_KURS.Count(e => e.Id == id) > 0;
        }
    }
}
