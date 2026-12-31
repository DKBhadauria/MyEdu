using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Mail;

namespace EmailSending.Demo
{
    class TestModel
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public int Salary { get; set; }
    }
    class Program
    {
        static void Main(string[] args)
        {
            try
            {
                List<TestModel> list1 = new List<TestModel>
                {
                    new TestModel { Id=1, Name="dk", Salary=12},
                    new TestModel { Id = 2, Name = "raaj", Salary = 15 },
                     new TestModel { Id = 3, Name = "tej", Salary = 10 },
                      new TestModel { Id = 1, Name = "dkb", Salary = 17 }
                };
                List<TestModel> list2 = new List<TestModel>
                {
                    new TestModel { Id=1, Name="dk", Salary=12},
                    new TestModel { Id = 2, Name = "raaj", Salary = 15 },
                };

                list1.RemoveAll(d => list2.Any(p => p.Id == d.Id && p.Name == d.Name));

                var dd = list2;


                using (MailMessage mail = new MailMessage())
                {
                    mail.From = new MailAddress("dddddd@gmail");
                    mail.To.Add("dddddd@gmail.com");
                    mail.Subject = "Hello World";
                    mail.Body = "<h1>Hello</h1>";
                    mail.IsBodyHtml = true;
                    //mail.Attachments.Add(new Attachment("C:\\file.zip"));

                    using (SmtpClient smtp = new SmtpClient("smtp.gmail.com", 587))
                    {
                        smtp.Credentials = new NetworkCredential("dddddd@gmail.com", "Pass");
                        smtp.EnableSsl = true;
                        smtp.Send(mail);
                    }
                }


            }

            catch (SmtpException ex)
            {
                throw new ApplicationException
                  ("SmtpException has occured: " + ex.Message);

                //getting this error: The SMTP server requires a secure connection or the client was not authenticated.
                  //The server response was: 5.7.0 Authentication Required. Learn more at
            }
            catch (Exception ex)
            {
                throw ex;
            }
        }
    }
}
