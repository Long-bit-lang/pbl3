using System.ComponentModel;
using System.Windows;
using HoSoMat.GUI.ViewModels;

namespace HoSoMat.GUI;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = _viewModel = viewModel;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && !_viewModel.CoTheRoiManHinh()) e.Cancel = true;
        if (!e.Cancel) _viewModel.KhiDongUngDung();
    }
}
