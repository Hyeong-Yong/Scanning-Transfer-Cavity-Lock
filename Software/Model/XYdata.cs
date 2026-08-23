public class XYdata {

    public XYdata() {
        x_list = new List<double>();
        y_list = new List<double>();
        sample_length = 0;
    }

    public XYdata(List<double> x_list, List<double> y_list, int sample_length = 0) {

        this.x_list = x_list;
        this.y_list = y_list;
        this.sample_length = sample_length;
    }


    public List<double> x_list { get; }
    public List<double> y_list { get; }
    public int sample_length { get; private set; }

    public void SampleLength(int length) {
        this.sample_length = length;
    }

    public XYdata Add(XYdata xyData) {
        this.x_list.AddRange(xyData.x_list);
        this.y_list.AddRange(xyData.y_list);
        this.sample_length += xyData.sample_length;
        return this;
    }

    public void Clear() {
        this.x_list.Clear();
        this.y_list.Clear();
        this.sample_length = 0;
    }

}

