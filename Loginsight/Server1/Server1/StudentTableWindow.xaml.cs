using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Server1
{
    /// <summary>
    /// Interaction logic for StudentTableWindow.xaml
    /// </summary>
    public partial class StudentTableWindow : Window
    {
        public StudentTableWindow()
        {
            InitializeComponent();
            
        }
        public void LoadTable(DataTable table)
        {
          
                studentGrid.ItemsSource = null;   
                studentGrid.Columns.Clear();      

                studentGrid.AutoGenerateColumns = true;  // ensure ON

                studentGrid.ItemsSource = table.DefaultView;
            
        }
        public void UpdateTable(List<Student> students)
        {
            studentGrid.ItemsSource = null;
            studentGrid.ItemsSource = students;
        }
        public void ClearTable()
        {
            studentGrid.ItemsSource = null;
        }
        private void studentGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {

        }
    }
}
