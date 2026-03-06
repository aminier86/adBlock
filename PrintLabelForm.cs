using System;
using System.Data.SqlClient;
using System.Net.Sockets;
using System.Text;
using System.Windows.Forms;

namespace EtiquetasPET
{
    public partial class PrintLabelForm : Form
    {
        // Connection string to the AppEtiquetasPET database.
        // Update the Data Source and credentials to match your environment.
        private const string ConnectionString =
            "Server=YOUR_SERVER;Database=AppEtiquetasPET;Integrated Security=True;";

        private void BtnImprimir_Click(object? sender, EventArgs e)
        {
            if (cmbImpresoras.SelectedItem == null)
            {
                MessageBox.Show("Por favor selecciona una impresora.", "Error",
                              MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtMaterial.Text))
            {
                MessageBox.Show("Debe indicar el material.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(txtAncho.Text))
            {
                MessageBox.Show("Debe indicar el ancho.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(txtEspesor.Text))
            {
                MessageBox.Show("Debe indicar el espesor.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(cmbMaquina.Text))
            {
                MessageBox.Show("Debe indicar una Maquina.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(cmbSilo.Text))
            {
                MessageBox.Show("Debe indicar un Silo.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(cmbOperador.Text))
            {
                MessageBox.Show("Debe indicar el Operador.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrWhiteSpace(cmbCalidad.Text))
            {
                MessageBox.Show("Debe indicar el Calidad.",
                              "Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                string printerName = cmbImpresoras.SelectedItem.ToString()!;

                int cantidad = 1;

                for (int i = 0; i < cantidad; i++)
                {
                    // Formatear fecha y hora correctamente
                    string fecha = DateTime.Now.ToString("yyyy.MM.dd");
                    string hora = DateTime.Now.ToString("hh:mm", System.Globalization.CultureInfo.InvariantCulture) +
                                 DateTime.Now.ToString(" tt", System.Globalization.CultureInfo.CreateSpecificCulture("en-US")).ToUpper();

                    // Obtener códigos seleccionados (usar SelectedValue, no ValueMember)
                    string maquinaCodigo = cmbMaquina.SelectedValue?.ToString() ?? "";
                    string siloCodigo = cmbSilo.SelectedValue?.ToString() ?? "";

                    // Producto corto seguro (evitar exception si el texto es corto)
                    string productoCorto = txtMaterial.Text.Length >= 3
                        ? txtMaterial.Text.Substring(0, 3)
                        : txtMaterial.Text;

                    string fechaJuliana = DateTime.Now.ToString("yy") + DateTime.Now.DayOfYear.ToString("D3");
                    string hora24 = DateTime.Now.ToString("HHss");

                    // Construir lote usando los valores reales seleccionados
                    string lote = maquinaCodigo + siloCodigo + fechaJuliana + hora24;

                    // Generar ZPL pasando los parámetros en el orden correcto
                    string zplCode = GenerarCodigoZPL(
                        txtMaterial.Text,    // material
                        lote,                // lote
                        txtJerarquia.Text,   // jerarquia
                        txtDescripcion.Text, // descripcion
                        txtAncho.Text,       // ancho
                        txtEspesor.Text,     // espesor
                        cmbOperador.Text,    // operador
                        cmbCalidad.Text,     // calidad
                        maquinaCodigo,       // maquina
                        siloCodigo,          // silo
                        fecha,
                        hora
                    );

                    if (!EnviarZPLAImpresora(printerName, zplCode))
                    {
                        MessageBox.Show($"Error al enviar la etiqueta {i + 1} a la impresora.",
                                      "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    // Registrar la lámina producida en la base de datos
                    try
                    {
                        InsertarLaminaProducida(
                            lote:     lote,
                            espesor:  txtEspesor.Text,
                            ancho:    txtAncho.Text,
                            fechaJul: fechaJuliana,
                            hora24:   hora24,
                            calidad:  cmbCalidad.Text,
                            operador: cmbOperador.Text,
                            agente:   maquinaCodigo,
                            material: txtMaterial.Text
                        );
                    }
                    catch (Exception dbEx)
                    {
                        MessageBox.Show(
                            $"Etiqueta impresa, pero no se pudo registrar en la base de datos: {dbEx.Message}",
                            "Advertencia", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }

                    if (i < cantidad - 1)
                        System.Threading.Thread.Sleep(100);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error",
                              MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        /// <summary>
        /// Inserts a produced laminate record into [AppEtiquetasPET].[dbo].[LaminasProducidas].
        /// </summary>
        private void InsertarLaminaProducida(
            string lote,
            string espesor,
            string ancho,
            string fechaJul,
            string hora24,
            string calidad,
            string operador,
            string agente,
            string material)
        {
            const string sql = @"
                INSERT INTO [dbo].[LaminasProducidas]
                    ([Lote], [Espesor], [Ancho], [FechaJul], [Hora24],
                     [Calidad], [Operador], [Agente], [Material])
                VALUES
                    (@Lote, @Espesor, @Ancho, @FechaJul, @Hora24,
                     @Calidad, @Operador, @Agente, @Material)";

            using var connection = new SqlConnection(ConnectionString);
            using var command = new SqlCommand(sql, connection);

            command.Parameters.Add("@Lote",     System.Data.SqlDbType.NVarChar, 50).Value  = lote;
            command.Parameters.Add("@Espesor",  System.Data.SqlDbType.NVarChar, 50).Value  = espesor;
            command.Parameters.Add("@Ancho",    System.Data.SqlDbType.NVarChar, 50).Value  = ancho;
            command.Parameters.Add("@FechaJul", System.Data.SqlDbType.NVarChar, 10).Value  = fechaJul;
            command.Parameters.Add("@Hora24",   System.Data.SqlDbType.NVarChar, 10).Value  = hora24;
            command.Parameters.Add("@Calidad",  System.Data.SqlDbType.NVarChar, 100).Value = calidad;
            command.Parameters.Add("@Operador", System.Data.SqlDbType.NVarChar, 100).Value = operador;
            command.Parameters.Add("@Agente",   System.Data.SqlDbType.NVarChar, 100).Value = agente;
            command.Parameters.Add("@Material", System.Data.SqlDbType.NVarChar, 200).Value = material;

            connection.Open();
            command.ExecuteNonQuery();
        }

        /// <summary>
        /// Sends ZPL code to a raw TCP socket printer.
        /// </summary>
        private static bool EnviarZPLAImpresora(string printerName, string zplCode)
        {
            try
            {
                // Resolve printer address (name or IP:port format "192.168.1.10:9100")
                string host = printerName;
                int port = 9100;

                if (printerName.Contains(':'))
                {
                    var parts = printerName.Split(':');
                    host = parts[0];
                    port = int.Parse(parts[1]);
                }

                using var client = new TcpClient(host, port);
                using var stream = client.GetStream();
                byte[] data = Encoding.UTF8.GetBytes(zplCode);
                stream.Write(data, 0, data.Length);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>
        /// Builds the ZPL label code from the provided field values.
        /// </summary>
        private static string GenerarCodigoZPL(
            string material,
            string lote,
            string jerarquia,
            string descripcion,
            string ancho,
            string espesor,
            string operador,
            string calidad,
            string maquina,
            string silo,
            string fecha,
            string hora)
        {
            return $@"^XA
^FO20,20^A0N,30,30^FDMaterial: {material}^FS
^FO20,60^A0N,30,30^FDLote: {lote}^FS
^FO20,100^A0N,25,25^FDJerarquia: {jerarquia}^FS
^FO20,130^A0N,25,25^FDDescripcion: {descripcion}^FS
^FO20,160^A0N,25,25^FDAncho: {ancho}  Espesor: {espesor}^FS
^FO20,190^A0N,25,25^FDOperador: {operador}  Calidad: {calidad}^FS
^FO20,220^A0N,25,25^FDMaquina: {maquina}  Silo: {silo}^FS
^FO20,250^A0N,25,25^FDFecha: {fecha}  Hora: {hora}^FS
^BY3,2,80^FO20,290^BCN,,Y,N^FD{lote}^FS
^XZ";
        }
    }
}
