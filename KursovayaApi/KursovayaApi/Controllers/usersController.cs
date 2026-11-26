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
    /// Контроллер таблицы Users_KURS. Реализован по образцу WebDemoApi.
    /// </summary>
    public class usersController : ApiController
    {
        private readonly KursDbEntities db = new KursDbEntities();

        // GET: api/users
        public IHttpActionResult Getusers()
        {
            try
            {
                var query = db.Users_KURS
                    .Include(u => u.Apartments_KURS);
                var result = query
                    .ToList()
                    .Select(u => new ResponseUser(u))
                    .ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return Content(HttpStatusCode.InternalServerError,
                    new { error = "Ошибка подключения к базе данных", detail = ex.Message });
            }
        }

        // GET: api/users/5
        [ResponseType(typeof(Users_KURS))]
        public IHttpActionResult Getusers(int id)
        {
            Users_KURS item = db.Users_KURS.Find(id);
            if (item == null)
                return NotFound();
            return Ok(item);
        }

        // PUT: api/users/5
        [ResponseType(typeof(void))]
        public IHttpActionResult Putusers(int id, Users_KURS item)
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
                if (!usersExists(id))
                    return NotFound();
                throw;
            }
            return StatusCode(HttpStatusCode.NoContent);
        }

        // POST: api/users
        [ResponseType(typeof(Users_KURS))]
        public IHttpActionResult Postusers(Users_KURS item)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            db.Users_KURS.Add(item);
            db.SaveChanges();
            return CreatedAtRoute("DefaultApi", new { id = item.Id }, item);
        }

        // DELETE: api/users/5
        [ResponseType(typeof(Users_KURS))]
        public IHttpActionResult Deleteusers(int id)
        {
            Users_KURS item = db.Users_KURS.Find(id);
            if (item == null)
                return NotFound();

            db.Users_KURS.Remove(item);
            db.SaveChanges();
            return Ok(item);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                db.Dispose();
            base.Dispose(disposing);
        }

        private bool usersExists(int id)
        {
            return db.Users_KURS.Count(e => e.Id == id) > 0;
        }
    }
}
