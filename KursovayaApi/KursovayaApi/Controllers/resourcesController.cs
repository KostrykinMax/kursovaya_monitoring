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
    /// Контроллер таблицы Resources_KURS. Реализован по образцу WebDemoApi.
    /// </summary>
    public class resourcesController : ApiController
    {
        private readonly KursDbEntities db = new KursDbEntities();

        // GET: api/resources
        public IHttpActionResult Getresources()
        {
            try
            {
                var query = db.Resources_KURS;
                var result = query
                    .ToList()
                    .Select(r => new ResponseResource(r))
                    .ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // GET: api/resources/5
        [ResponseType(typeof(Resources_KURS))]
        public IHttpActionResult Getresources(int id)
        {
            Resources_KURS item = db.Resources_KURS.Find(id);
            if (item == null)
                return NotFound();
            return Ok(item);
        }

        // PUT: api/resources/5
        [ResponseType(typeof(void))]
        public IHttpActionResult Putresources(int id, Resources_KURS item)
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
                if (!resourcesExists(id))
                    return NotFound();
                throw;
            }
            return StatusCode(HttpStatusCode.NoContent);
        }

        // POST: api/resources
        [ResponseType(typeof(Resources_KURS))]
        public IHttpActionResult Postresources(Resources_KURS item)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            db.Resources_KURS.Add(item);
            db.SaveChanges();
            return CreatedAtRoute("DefaultApi", new { id = item.Id }, item);
        }

        // DELETE: api/resources/5
        [ResponseType(typeof(Resources_KURS))]
        public IHttpActionResult Deleteresources(int id)
        {
            Resources_KURS item = db.Resources_KURS.Find(id);
            if (item == null)
                return NotFound();

            db.Resources_KURS.Remove(item);
            db.SaveChanges();
            return Ok(item);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                db.Dispose();
            base.Dispose(disposing);
        }

        private bool resourcesExists(int id)
        {
            return db.Resources_KURS.Count(e => e.Id == id) > 0;
        }
    }
}
